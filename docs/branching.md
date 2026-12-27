# Quy ước nhánh

Từ 26/12/2026 repo chỉ còn hai nhánh:

| Nhánh | Dùng để |
|---|---|
| `dev` | Làm việc hằng ngày. Mọi thay đổi commit (hoặc merge nhánh tạm) vào đây trước |
| `main` | Bản đã kiểm tra. Chỉ merge `dev` vào `main` khi đủ các bước dưới đây |

Trước khi merge `dev` vào `main`:
- Backend: `dotnet build`, `dotnet test`; khi đổi phần dùng DB thì chạy thêm
  `SAIHANH_DB_TESTS=1 Database__Name=saihanh_public dotnet test`.
- Frontend: `npm run lint`, `npx tsc --noEmit`, `npm test`, và `npm run build` khi đổi cấu hình hoặc route.

Việc lớn có thể mở nhánh tạm từ `dev` (`feat/…`, `fix/…`). Xong việc thì merge lại vào `dev` rồi xóa nhánh tạm.
Không force-push `main`.

## Tag lưu trữ

Lúc dọn 26/12/2026, tất cả nhánh cũ đều đã nằm trọn trong `dev` (0 commit riêng), nên **không có tag `archive/*` nào**
và không mất code nào. Đã xóa 59 nhánh trên origin và 84 nhánh local.

Nếu sau này cần giữ một nhánh trước khi xóa, tạo tag lưu trữ rồi khôi phục lại khi cần:

```bash
git tag archive/<tên-nhánh> <tên-nhánh> && git push origin archive/<tên-nhánh>
git checkout -b <tên-nhánh> archive/<tên-nhánh>
```
