"""
Prints SQL that sets the shared demo password on the demo accounts (@saihanh.example) of the LOCAL database.
The password comes from the DEMO_PASSWORD environment variable; the output must be piped (into mysql), never shown:
the script refuses to write to a terminal. Use scripts/demo/set-demo-password.sh, which backs the database up first.

Hash format = ASP.NET Core PasswordHasher V3, as the backend uses it (SecurityRegistration.cs,
AuthOptions.PasswordHashIterations): 0x01 | PRF=HMACSHA512 (2) | iterations | salt length | salt | 32-byte subkey,
all integers big-endian, base64. A fresh salt per account.
"""
import base64
import hashlib
import os
import secrets
import struct
import sys

ITERATIONS = 210_000          # AuthOptions.PasswordHashIterations
PRF_HMAC_SHA512 = 2           # KeyDerivationPrf.HMACSHA512
SALT_BYTES = 16
SUBKEY_BYTES = 32
MIN_LENGTH, MAX_LENGTH = 12, 128   # PasswordRules
ACCOUNTS = [
    "demo01@saihanh.example", "demo02@saihanh.example", "demo03@saihanh.example", "demo04@saihanh.example",
    "nhanvien.hn@saihanh.example", "quanly.hn@saihanh.example", "quantri@saihanh.example",
]


def v3_hash(password: str) -> str:
    salt = secrets.token_bytes(SALT_BYTES)
    subkey = hashlib.pbkdf2_hmac("sha512", password.encode("utf-8"), salt, ITERATIONS, SUBKEY_BYTES)
    header = b"\x01" + struct.pack(">III", PRF_HMAC_SHA512, ITERATIONS, SALT_BYTES)
    return base64.b64encode(header + salt + subkey).decode("ascii")


def main() -> int:
    if sys.stdout.isatty():
        print("Không in SQL ra màn hình: hãy dùng set-demo-password.sh (đẩy thẳng vào mysql).", file=sys.stderr)
        return 2
    password = os.environ.get("DEMO_PASSWORD", "")
    # C# counts UTF-16 units; the same for every character a keyboard types in practice.
    if not MIN_LENGTH <= len(password.encode("utf-16-le")) // 2 <= MAX_LENGTH:
        print(f"DEMO_PASSWORD cần từ {MIN_LENGTH} đến {MAX_LENGTH} ký tự (quy tắc của server).", file=sys.stderr)
        return 2
    lines = ["SET NAMES utf8mb4;", "START TRANSACTION;", "SET @changed = 0;"]
    for email in ACCOUNTS:
        lines.append(f"UPDATE users SET password_hash = '{v3_hash(password)}' WHERE email = '{email}';")
        lines.append("SET @changed = @changed + ROW_COUNT();")
    lines += ["COMMIT;", "SELECT CONCAT('Đã đặt mật khẩu demo cho ', @changed, '/7 tài khoản') AS ket_qua;"]
    sys.stdout.write("\n".join(lines) + "\n")
    return 0


if __name__ == "__main__":
    sys.exit(main())
