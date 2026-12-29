# Shared by smoke.sh and prepare-defense.sh (source it, do not run it).
# A throw-away backend on its own port with the public-demo settings on saihanh_public, signed-in sessions as cookie
# jars, and JSON calls through curl. Passwords are read from the environment by jq ($ENV), never put on a command line,
# in a file or in a log.

readonly DEMO_DB=saihanh_public
readonly DEMO_CONTAINER=saihanh-mysql
readonly API_PORT="${SMOKE_PORT:-5199}"
readonly API="http://127.0.0.1:$API_PORT"
readonly API_WAIT_SECONDS=120
api_pid=""
API_WORK=""

ok() { printf '✅ %s\n' "$*"; }
bad() { printf '❌ %s\n' "$*"; }

db_query() {
  docker exec -i "$DEMO_CONTAINER" sh -c \
    'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysql -uroot -N --default-character-set=utf8mb4 "$1"' sh "$1"
}

# Starts the API from the current build, with the settings of public-demo.sh. No Gemini key (the assistant answers by
# rules) and no forecast job (it would rewrite forecasts while the smoke test reads them).
api_start() {
  local log="$1" i
  if lsof -nP -iTCP:"$API_PORT" -sTCP:LISTEN >/dev/null 2>&1; then
    bad "cổng $API_PORT đang bận (đặt SMOKE_PORT khác)"; return 1
  fi
  API_WORK=$(mktemp -d)
  dotnet build backend/src/TravelHub.Api -v quiet -nologo >"$log" 2>&1 \
    || { bad "build backend lỗi, xem $log"; return 1; }
  env ASPNETCORE_ENVIRONMENT=Development ASPNETCORE_URLS="$API" \
    Database__Name="$DEMO_DB" \
    Booking__SimulatedPaymentEnabled=true \
    Booking__ReminderEnabled=false \
    RevenueManagement__FareClassesEnabled=true \
    Forecast__Enabled=false \
    Ai__GeminiApiKey= \
    Google__ClientId= \
    dotnet run --no-build --no-launch-profile --project backend/src/TravelHub.Api >>"$log" 2>&1 &
  api_pid=$!
  for ((i = 0; i < API_WAIT_SECONDS; i++)); do
    curl -fsS -o /dev/null --max-time 5 "$API/api/health/database" 2>/dev/null && return 0
    kill -0 "$api_pid" 2>/dev/null || { bad "backend dừng, xem $log"; return 1; }
    sleep 1
  done
  bad "backend không lên sau ${API_WAIT_SECONDS}s, xem $log"; return 1
}

api_stop() {
  [[ -n "$api_pid" ]] && kill "$api_pid" 2>/dev/null || true
  # dotnet run starts the API as a child process; the port was free before, so whatever holds it now is ours.
  lsof -nP -iTCP:"$API_PORT" -sTCP:LISTEN -t 2>/dev/null | xargs kill 2>/dev/null || true
  [[ -n "$API_WORK" ]] && rm -rf "$API_WORK"
  api_pid=""
}

# call <session> <METHOD> <path> [json]: prints the body; HTTP status in $API_STATUS. Sessions are cookie jars.
call() {
  local session="$1" method="$2" path="$3" body="${4:-}" jar="$API_WORK/$1.jar" out="$API_WORK/out.json"
  local args=(-sS -o "$out" -w '%{http_code}' -X "$method" -b "$jar" -c "$jar" -H 'Content-Type: application/json')
  [[ -f "$API_WORK/$session.csrf" ]] && args+=(-H "X-CSRF-Token: $(cat "$API_WORK/$session.csrf")")
  if [[ -n "$body" ]]; then API_STATUS=$(printf '%s' "$body" | curl "${args[@]}" --data-binary @- "$API$path")
  else API_STATUS=$(curl "${args[@]}" "$API$path"); fi
  # Also on disk: `x=$(call ...)` runs in a subshell, where the variable would be lost.
  printf '%s' "$API_STATUS" >"$API_WORK/status"
  cat "$out"
}

# HTTP status of the last call, also after `x=$(call ...)`.
http_status() { cat "$API_WORK/status"; }

refresh_csrf() {
  call "$1" GET /api/auth/csrf | jq -r '.token' >"$API_WORK/$1.csrf"
}

# sign_in <session> <email>: DEMO_PASSWORD comes from the environment through jq, not through argv.
sign_in() {
  local session="$1" body
  refresh_csrf "$session"
  body=$(SIGN_IN_EMAIL="$2" jq -n '{email: $ENV.SIGN_IN_EMAIL, password: $ENV.DEMO_PASSWORD}')
  call "$session" POST /api/auth/login "$body" >/dev/null
  [[ "$(http_status)" == 200 ]] || return 1
  # The antiforgery token is bound to the signed-in user: a new one after sign-in.
  refresh_csrf "$session"
}
