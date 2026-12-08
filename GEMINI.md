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
- **Sổ cái Thanh toán Bất biến (`OrderPayments`), `OrderStateMachine` & Hạn giữ tồn (`HoldExpiresAt`)**:
  - `Order.PaidAmount` luôn được tính lại từ `SUM(OrderPayments.Amount)` trong SQL Transaction; cấm ghi đè tay `PaidAmount` qua `PUT /api/Orders/{id}/Payment` (trừ khi hủy đơn); mọi khoản thu/hoàn mới bắt buộc đi qua `POST /api/Orders/{id}/payments` (bút toán hoàn âm chỉ dành cho `Admin`/`Manager` và phải có `Note`).
  - `OrderStateMachine` khóa cứng chiều chuyển trạng thái hợp lệ và khóa vĩnh viễn khi đơn đạt `COMPLETED` hoặc `CANCELLED`; hủy đơn đã `SHIPPED` chỉ cho phép `Admin`/`Manager`.
  - Đơn `PENDING` chưa thu đủ được gắn hạn giữ hàng `HoldExpiresAt`; `ExpiredOrderHoldReleaseWorker` tự động hủy các đơn `PENDING` quá hạn và ghi sổ kho với `ReferenceType = "EXPIRED_HOLD"`.
- **Bảo mật Xác thực, RBAC 5 Vai trò, PII Masking & Go-Live Hardening**:
  - Google Login bắt buộc `payload.EmailVerified == true` và tài khoản phải đã được Admin cấp sẵn (`IsActive == true`) trong bảng `Users`; tuyệt đối không tự động tạo user mới và không hardcode email cá nhân (thay bằng quy tắc bảo vệ Admin đang hoạt động cuối cùng).
  - Bổ sung `FailedLoginCount`, `LockoutEndUtc` (khóa tạm 15 phút sau 5 lần sai mật khẩu, trả `429`) và `TokenVersion` (thu hồi JWT tức thì qua `/api/Auth/logout-all` và khi đổi quyền/khóa tài khoản).
  - `UseForwardedHeaders()` sử dụng `Networking:TrustedProxies`/`TrustedNetworks` với `ForwardLimit = 1` trước `UseRateLimiter()`; chính sách `"ai_quota"` bảo vệ `ChatController`.
  - Xử lý ngoại lệ tập trung qua `AppException` + Global Exception Handler ẩn stack trace ở Production (chỉ trả `correlationId`), và `FileUploadService` xác thực Magic Bytes ảnh + giới hạn 5MB + tên `Guid`.
  - Phân quyền RBAC gồm 5 vai trò (`Admin`, `Manager`, `WarehouseStaff`, `SalesStaff`, `Employee`): `ReportsController` & Copilot `reports` yêu cầu `Admin`/`Manager`; `UsersController` & Copilot `security_audit` chỉ `Admin`; dữ liệu gửi AI ngoài được che PII qua `PiiMasker` (`AiSecurity:AnonymizePiiBeforeExternalCall`).
  - Truy vấn SQL Server không sử dụng `.ToLower()`/`.ToUpper()` trong EF LINQ; khởi động DB fail-fast; `/health/ready` kiểm tra pending migrations và bảng `Users`; EF Core `Database.MigrateAsync()` (bọc `sp_getapplock`) là nguồn chân lý duy nhất quản trị schema (đã loại bỏ `SchemaUpgradeHelper` / runtime patch).
  - Toàn bộ luồng AI Chat và AI Copilot bắt buộc đi qua cổng duy nhất `ILlmGatewayService` (`LlmGatewayService`: Exponential Backoff Retry cho `429`/`502`/`503`/`504`, che PII trước khi rời backend, kiểm soát ngân sách `AiSecurity:DailyTokenBudget`, và ghi nhận `khoxr_ai_tokens_total` / `khoxr_ai_estimated_cost_usd`).
  - Cấu hình `KhoBackend/Program.cs` phân tách theo nhóm Extension Methods trong `KhoBackend/Extensions/`.
  - Giao diện Web `KhoBackend/wwwroot/` giữ kiến trúc Native ES Modules (shell `index.html` < 12 KB + `wwwroot/views/*.html` nạp qua `view_loader.js`, `orders`/`products`/`inventory` chia nhỏ sub-modules) với mọi file `.html`/`.js`/`.css` trả `Cache-Control: no-cache, must-revalidate` và kiểm định bởi `web-tests/*.test.mjs`.
  - Flutter `lib/core/services/pdf_invoice_service.dart` giữ vai trò Facade tương thích ngược (< 80 dòng), điều phối sang `lib/core/services/pdf/` (`PdfDocumentTheme`, `OrderInvoicePdfBuilder`, `InventoryVoucherPdfBuilder`, `ReportPdfBuilder`).
  - `AiApiConfig.ApiKey` mã hóa qua `IDataProtectionProvider` (`AiApiKeyProtector`, tiền tố `DP1:`) tại `DataProtection:KeysDirectory`.
  - Các API `GET` không phân trang cũ giới hạn trần qua `Pagination:MaxUnpagedItems` (mặc định 1000); bật `ResponseCompression` (Brotli/Gzip), tái kiểm cache `.html`/`.js`/`.css` (`no-cache, must-revalidate`) và rolling daily log (`logs/khoxr-*.log`).
- **Kiến trúc Enterprise High-Concurrency & Observability**:
  - **Rotating Refresh Tokens & Reuse Detection**: Chỉ lưu mã băm `SHA-256` (`RefreshTokens`), xoay vòng theo `FamilyId`, phát hiện dùng lại token đã thu hồi sẽ thu hồi cả `FamilyId` và tăng `User.TokenVersion`; quản lý/thu hồi phiên theo thiết bị qua `/api/Auth/sessions`.
  - **Chống trùng giao dịch (`Idempotency-Key`) & Multi-Node Locking**: Endpoint ghi trọng yếu (`Orders`, `OrderPayments`, `OrderReturns`, `InventoryVouchers`) dùng `[IdempotentEndpoint]` (`IdempotencyRecords`, hoàn trả replay `X-Idempotency-Replayed`, chặn payload lệch `422`); hỗ trợ `IDistributedCache` (`Cache:Provider = "Memory" | "Redis"`) và `MigrationLockHelper` (`sp_getapplock`) khi chạy đa node.
  - **Hoàn trả hàng từng phần (`OrderReturns`) & Quản lý Lô FEFO (`ProductBatches`)**: Hoàn trả hàng tạo bút toán âm tự động trong `OrderPayments` và phiếu nhập kho `ORDER_RETURN` (nếu hàng lành); xuất kho bán hàng tự động trừ từ các lô còn tồn có hạn sử dụng sớm nhất (FEFO).
  - **Lưu trữ Ảnh Đám mây (`IFileStorageProvider`) & Chống Image Bomb**: Chuyển đổi linh hoạt `Storage:Provider = "Local" | "S3"` (AWS S3/R2/MinIO), kiểm tra header pixel thực tế via `ImageHeaderInspector` (chặn ảnh vượt `8000x8000 px` hoặc `25 MP`) và rate limit `"upload_quota"`.
  - **OpenTelemetry, Prometheus `/metrics` & Keyset Pagination**: Thu thập số liệu thời gian thực bằng `KhoTelemetry` (`Meter` `"KhoXR.Enterprise"`, `ActivitySource` `"KhoXR.Tracing"`), xuất `/metrics` chỉ cho `Admin` hoặc `X-Metrics-Key` (`Metrics:ScrapeApiKey`); hỗ trợ Keyset Seek (`AfterId`/`CursorDate`, `NextCursorId`/`NextCursorDate`) trên `/api/Products/paged` và `/api/Orders/paged`.

## 4. QUY TRÌNH TỰ NGHIỆM THU
- Sau mỗi giai đoạn chỉnh sửa Backend, bắt buộc chạy `dotnet build KhoBackend/KhoBackend.csproj` và sửa đến khi **0 Error**.
- Sau mỗi giai đoạn chỉnh sửa Web Admin, bắt buộc chạy `node --test web-tests/*.test.mjs` và đảm bảo PASS 100%.
- Sau mỗi giai đoạn chỉnh sửa Flutter, bắt buộc chạy `flutter analyze` và sửa đến khi không còn lỗi biên dịch.
