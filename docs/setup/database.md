# Cài đặt database (MySQL 8)

Backend dùng MySQL 8.0.19 trở lên (cần CHECK constraint và cú pháp `INSERT ... AS new` của migration 013).
Tên database không gắn cứng trong code; database đang dùng của nhóm là `saihanh_db`.

## Khóa cấu hình (user-secrets)

Chạy trong `backend/src/TravelHub.Api`:

```powershell
dotnet user-secrets set "Database:Host" "<DB_HOST>"
dotnet user-secrets set "Database:Port" "<DB_PORT>"
dotnet user-secrets set "Database:Username" "<DB_USER>"
dotnet user-secrets set "Database:Password" "<DB_PASSWORD>"
dotnet user-secrets set "Database:Name" "<DB_NAME>"
dotnet user-secrets set "Database:SslCa" "<ĐƯỜNG_DẪN_TUYỆT_ĐỐI_TỚI_ca.pem>"
```

- Kết nối luôn dùng TLS `VerifyFull` (kiểm tra chứng chỉ và hostname). Không có khóa nào để hạ mức TLS.
- `SslCa` là đường dẫn tuyệt đối tới file CA đọc được trên máy. **Không** đặt file CA trong repo.
- Thiếu khóa hoặc sai cấu hình: API trả 503 theo định dạng lỗi chung, không lộ thông tin kết nối.

## Tạo database mới

1. Tạo một database rỗng (người vận hành tự tạo, tên tùy chọn).
2. Chạy migration và seed theo đúng thứ tự trong [thứ tự migration và seed](../database/migrations.md).
3. Kiểm tra bằng `database/checks/migration_status.sql` (hướng dẫn trong cùng tài liệu).

## MySQL trên máy bằng docker-compose (10.3)

Dùng khi phát triển, chạy thử migration mới hoặc demo không có mạng, thay cho database dùng chung trên cloud.
Dữ liệu chỉ nằm trên máy bạn (volume Docker `saihanh-mysql-data`), cổng chỉ mở cho `127.0.0.1`.

Cần: Docker Desktop và `openssl` (macOS/Linux có sẵn; Windows chạy script trong **Git Bash**).

1. Ở thư mục gốc repo, chép `.env.example` thành `.env` và đổi hai mật khẩu. `.env` không được commit.
2. Tạo chứng chỉ TLS cho máy này (một lần):

   ```bash
   bash database/local/make-certs.sh
   ```

   Script tạo một CA riêng và chứng chỉ server cho `localhost`/`127.0.0.1` trong `.local/mysql-certs/`
   (git bỏ qua). Nhờ đó backend vẫn kết nối bằng `VerifyFull` như với cloud; không có cấu hình nào hạ mức TLS.
   CA này chỉ dùng cho máy của bạn, không gửi cho người khác.
3. Khởi động:

   ```bash
   docker compose up -d
   docker compose logs -f mysql   # lần đầu: chạy toàn bộ migration rồi seed, khoảng 1-2 phút
   ```

   Lần đầu (volume rỗng), `database/local/init-db.sh` chạy **mọi migration theo số rồi mọi seed theo số**, dừng
   ngay ở file lỗi. `docker compose ps` báo `healthy` là xong.
4. Trỏ backend vào database này (trong `backend/src/TravelHub.Api`, giá trị lấy từ `.env`):

   ```bash
   dotnet user-secrets set "Database:Host" "localhost"
   dotnet user-secrets set "Database:Port" "3307"
   dotnet user-secrets set "Database:Username" "saihanh_app"
   dotnet user-secrets set "Database:Password" "<LOCAL_DB_PASSWORD>"
   dotnet user-secrets set "Database:Name" "saihanh_db"
   dotnet user-secrets set "Database:SslCa" "<ĐƯỜNG_DẪN_TUYỆT_ĐỐI>/.local/mysql-certs/ca.pem"
   ```

   Quay lại cloud thì đặt lại các khóa này theo mục trên.

Thao tác thường dùng:

| Việc | Lệnh |
|---|---|
| Dừng (giữ dữ liệu) | `docker compose stop` |
| Xóa sạch và tạo lại từ migration + seed | `docker compose down -v` rồi `docker compose up -d` |
| Chạy một migration mới trên database đang có | `docker compose exec -T mysql sh -c 'mysql -uroot -p"$MYSQL_ROOT_PASSWORD" "$MYSQL_DATABASE"' < database/migrations/<file>.sql` |
| Mở `mysql` CLI | `docker compose exec mysql sh -c 'mysql -uroot -p"$MYSQL_ROOT_PASSWORD" "$MYSQL_DATABASE"'` |

Script chỉ chạy khi chính bạn khởi động container; nó không bao giờ kết nối tới database trên cloud.

## Sao lưu và khôi phục

Xem [sao lưu và khôi phục](../database/backup-restore.md).
