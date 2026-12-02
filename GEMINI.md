  # QUY TẮC BẤT BIẾN CHO QUÁ TRÌNH REFACTORING

Tài liệu này quy định các nguyên tắc bắt buộc phải tuân thủ xuyên suốt quá trình refactoring dự án (bao gồm `KhoBackend`, Web UI `KhoBackend/wwwroot` và ứng dụng Flutter `lib/`).

## 1. BẢO TOÀN HỢP ĐỒNG API (ZERO BREAKING CHANGES)
- Giữ nguyên **100%** URL routes, HTTP methods, status codes, cấu trúc phân trang/lọc và tên trường JSON (casing) mà `KhoBackend` đang trả về, vì cả `KhoBackend/wwwroot/app.js` lẫn ứng dụng Flutter trong `lib/` đều đang gọi trực tiếp các endpoint này.
- Không tự ý đổi tên field, đổi kiểu dữ liệu trả về hoặc thay đổi format error response nếu chưa được kiểm chứng tương thích ngược hoàn toàn ở cả Web và Flutter.
- Giữ nguyên kiểu trả về mảng JSON của toàn bộ endpoint `GET` gốc (`/api/Products`, `/api/Orders`, `/api/InventoryVouchers`, `/api/InventoryTransactions`, `/api/Customers`, `/api/Suppliers`, `/api/AuditLogs`); mọi truy vấn phân trang/lọc quy mô lớn phải dùng nhánh chuyên biệt `/api/.../paged` trả về `PagedResultDto<T>` và Dashboard dùng `GET /api/dashboard/summary`.

## 2. BẢO TOÀN NGHIỆP VỤ & GIAO DIỆN
- Giữ nguyên toàn bộ tính năng nghiệp vụ hiện có.
- Giữ nguyên câu chữ tiếng Việt trên giao diện.
- Giữ nguyên phong cách thiết kế **Glassmorphism** của cả giao diện Web và Flutter.

## 3. NGUYÊN TẮC AN TOÀN DỮ LIỆU & HỆ QUẢN TRỊ CSDL
- Hệ thống chỉ sử dụng duy nhất **Microsoft SQL Server** (`Microsoft.EntityFrameworkCore.SqlServer`), tuyệt đối **cấm** dùng SQLite hoặc `InMemoryDatabase` ở cả project chính (`KhoBackend`) lẫn project kiểm thử (`KhoBackend.Tests`).
- Mọi thao tác làm thay đổi số lượng tồn kho (`Product`), tạo/hủy/cập nhật đơn hàng (`Order`), cập nhật/xóa sản phẩm, hoặc tạo phiếu kho (`InventoryVoucher`, `InventoryTransaction`) đều bắt buộc nằm trong `CreateExecutionStrategy().ExecuteAsync(...)` kết hợp `BeginTransactionAsync(IsolationLevel.ReadCommitted)` và **Cơ chế Chống Overselling & Kiểm soát Đồng thời** (`StockLockHelper`: khóa dòng SQL Server `WITH (UPDLOCK, ROWLOCK)` theo thứ tự khóa xác định `Order -> Customer -> Product.Id ASC`, cộng dồn dòng trùng trước khi kiểm tồn, không kiểm tra tồn mềm với đơn `PENDING`, `Product.RowVersion` `[Timestamp]`, và ràng buộc cứng `CHECK [StockQuantity] >= 0`), có rollback khi xảy ra lỗi.
- Tuyệt đối không trả trực tiếp trường mật khẩu băm hoặc khóa bí mật (`AiApiConfig` API Key dạng thô chưa che) ra response API.
- Khóa ký JWT đọc bắt buộc từ biến môi trường `JWT_SECRET_KEY` (>= 32 ký tự); không lưu tài khoản/mật khẩu mặc định trong mã nguồn hay `SeedData/users.json` (chỉ Bootstrap Admin qua `KHO_BOOTSTRAP_ADMIN_USER` & `KHO_BOOTSTRAP_ADMIN_PASSWORD` khi bảng `Users` trống).
- Giá bán và `TotalAmount` đơn hàng phải được tính lại hoàn toàn tại Server bằng `decimal(18,2)` từ bảng `Products`; Web Portal dùng `HttpOnly; SameSite=Strict` Cookie và `escapeHtml`, Flutter dùng `flutter_secure_storage` và chặn cleartext HTTP ở bản Release.
- Hệ thống **Contextual AI Copilot 9 phân hệ** (`/api/chat/copilot`, `/api/chat/autofill-product`, `/api/chat/suggest-restock-draft`, `/api/chat/suggest-order-upsell`) phải đọc dữ liệu SQL Server bằng `.AsNoTracking()`, tính tiền bằng `decimal(18,2)`, chặn `403 Forbidden` khi non-Admin gọi `module = "security_audit"`, và bọc `escapeHtml()` trên mọi nội dung AI hiển thị ở Web Portal; cấu hình qua nút `🔑 API AI` ngay trên thanh Copilot.
- **Tối ưu Hiệu năng SQL Server (Dashboard Summary & Server-side Pagination)**:
  - `GET /api/dashboard/summary` tổng hợp KPI, chuỗi biểu đồ 7 ngày và Top 8 danh sách cảnh báo/nổi bật trực tiếp bằng `.AsNoTracking()` + `decimal(18,2)` trên SQL Server (~3–5 KB/request), tuyệt đối không tải toàn bộ bảng Products/Orders về Dashboard.
  - Các endpoint `/api/.../paged` (`Products`, `Orders`, `InventoryVouchers`, `InventoryTransactions`, `Customers`, `Suppliers`, `AuditLogs`) bắt buộc dùng `.AsNoTracking()`, ràng buộc `Page >= 1` và `PageSize` trong khoảng `[1..100]`, sắp xếp xác định (tie-breaker theo `Id`), tính `Summary` bằng truy vấn SQL tổng hợp, và phân trang `OFFSET ... FETCH` (`.Skip().Take()`) ngay trên SQL Server có hỗ trợ bởi non-clustered indexes (`IX_Products_Sku`, `IX_Products_Name`, `IX_Products_CreatedAt`, `IX_InventoryVouchers_VoucherDate_Type`, `IX_InventoryTransactions_TransactionDate_Type`, `IX_AuditLogs_CreatedAt`).
- **Go-Live Infrastructure & Production Hardening**:
  - `UseForwardedHeaders()` (`XForwardedFor | XForwardedProto`) phải chạy trước `UseRateLimiter()`; chính sách `"ai_quota"` (`RateLimiting:AiRequestsPerMinute`, mặc định 25 lượt/phút theo User) bảo vệ toàn bộ endpoint sinh AI tại `ChatController`.
  - `AiApiConfig.ApiKey` phải được mã hóa qua `IDataProtectionProvider` (`AiApiKeyProtector`, tiền tố `DP1:`) với key ring lưu bền vững tại `DataProtection:KeysDirectory` và hỗ trợ fallback đọc các bản ghi cũ chưa có tiền tố `DP1:`.
  - Trạng thái `User.IsActive` & `Role` được kiểm tra qua `IMemoryCache` (TTL 60s) trong `JwtBearerEvents.OnTokenValidated` và xóa cache tức thì tại `UserService` khi khóa/xóa/đổi quyền user.
  - Các API `GET` không phân trang cũ bị giới hạn trần an toàn qua `Pagination:MaxUnpagedItems` (mặc định 1000); `SchemaUpgradeHelper` bật/tắt qua `Database:EnableRuntimeSchemaPatch`; mọi phản hồi đính kèm `X-Correlation-ID`, ghi rolling daily log (`logs/khoxr-*.log`), ẩn stack trace ở Production, bật `ResponseCompression` (Brotli/Gzip), tái kiểm cache `.html`/`.js`/`.css` (`no-cache, must-revalidate`) và cung cấp `/health`, `/health/ready`.

## 4. QUY TRÌNH TỰ NGHIỆM THU
- Sau mỗi giai đoạn chỉnh sửa Backend, bắt buộc chạy `dotnet build KhoBackend/KhoBackend.csproj` và sửa đến khi **0 Error**.
- Sau mỗi giai đoạn chỉnh sửa Flutter, bắt buộc chạy `flutter analyze` và sửa đến khi không còn lỗi biên dịch.
