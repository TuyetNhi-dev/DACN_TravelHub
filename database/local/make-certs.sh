#!/usr/bin/env bash
# Local-only TLS for the docker-compose MySQL: a throwaway CA and a server certificate for localhost/127.0.0.1,
# so the backend keeps SslMode=VerifyFull (it never lowers TLS). Output goes to .local/mysql-certs/ (git-ignored).
# Windows: run in Git Bash, which ships openssl.
set -euo pipefail

root="$(cd "$(dirname "$0")/../.." && pwd)"
out="$root/.local/mysql-certs"
days=825

if [ -f "$out/ca.pem" ] && [ "${1:-}" != "--force" ]; then
  echo "Đã có chứng chỉ trong $out (thêm --force để tạo lại)."
  exit 0
fi
mkdir -p "$out"
cd "$out"

# Explicit v3 CA extensions: LibreSSL (macOS) otherwise makes a v1 certificate that TLS clients refuse as a CA.
printf '%s\n' "[req]" "distinguished_name=dn" "[dn]" "[v3_ca]" "basicConstraints=critical,CA:TRUE" \
  "keyUsage=critical,keyCertSign,cRLSign" "subjectKeyIdentifier=hash" > ca.cnf
openssl req -x509 -newkey rsa:2048 -nodes -days "$days" -subj "/CN=SaiHanh Local Dev CA" \
  -config ca.cnf -extensions v3_ca -keyout ca-key.pem -out ca.pem
openssl req -newkey rsa:2048 -nodes -subj "/CN=localhost" -keyout server-key.pem -out server.csr
printf "subjectAltName=DNS:localhost,IP:127.0.0.1\nextendedKeyUsage=serverAuth\n" > server.ext
openssl x509 -req -in server.csr -CA ca.pem -CAkey ca-key.pem -CAcreateserial -days "$days" \
  -extfile server.ext -out server-cert.pem
rm -f server.csr server.ext ca.srl ca.cnf
# mysqld runs as another user inside the container and must read the key; this CA is for this machine only.
chmod 644 server-key.pem server-cert.pem ca.pem
chmod 600 ca-key.pem

echo "Đã tạo chứng chỉ. Database:SslCa = $out/ca.pem"
