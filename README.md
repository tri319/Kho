# KhoXR — Hệ Thống Quản Lý Kho & Bán Hàng Đa Nền Tảng

**KhoXR** là giải pháp quản lý kho hàng, xuất nhập tồn, đơn hàng, công nợ và báo cáo tài chính đa nền tảng, được xây dựng theo kiến trúc phân tầng hiện đại với **ASP.NET Core 8 Web API**, **Web Admin Portal (ES Modules + Glassmorphism)** và **Ứng dụng Mobile Flutter (Riverpod + Repository Pattern)**.

---

## Tính năng nổi bật

- **Quản lý Sản phẩm & Danh mục**: Theo dõi giá bán, giá vốn, biên lợi nhuận, ngưỡng tồn kho tối thiểu, ngày sản xuất / hạn sử dụng (cảnh báo cận date, hết hạn, hàng tồn lâu >60 ngày) và in tem mã vạch PDF.
- **Xuất – Nhập – Tồn & Phiếu Kho**: Lập phiếu nhập/xuất/kiểm kê nhiều mặt hàng với chữ ký số 5 bên, tự động cập nhật tồn kho trong **Database Transaction** an toàn đồng thời.
- **Chống Overselling & Kiểm soát Khóa Đồng thời trên SQL Server**: Kết hợp **4 lớp bảo vệ** (`StockLockHelper` sử dụng khóa dòng chủ động `WITH (UPDLOCK, ROWLOCK)` dưới `IsolationLevel.ReadCommitted` theo thứ tự khóa xác định `Order -> Customer -> Product.Id ASC` chống deadlock AB-BA; cộng dồn sản phẩm trùng dòng và trừ tồn cứng ngay cả với đơn `PENDING`; Concurrency Token `Product.RowVersion`; và `CHECK CONSTRAINT` `CK_Products_Stock_NonNegative` đảm bảo `[StockQuantity] >= 0` tuyệt đối trong SQL Server).
- **Quản lý Đơn hàng, Sổ cái Thanh toán (`OrderPayments`) & Giao nhận (POD)**: Tạo đơn hàng, kiểm tra tồn kho tự động, ghi nhận thanh toán nhiều đợt vào Sổ cái bất biến (`GET/POST /api/Orders/{id}/payments`), máy trạng thái đơn hàng chặt chẽ (`OrderStateMachine`), tự động nhả tồn đơn `PENDING` quá hạn (`HoldExpiresAt` + `ExpiredOrderHoldReleaseWorker`, `ReferenceType = "EXPIRED_HOLD"`), chụp ảnh bàn giao kèm tọa độ GPS và xuất **Hóa đơn PDF tiếng Việt** (font Roboto OFL).
- **Đối tác (Khách hàng & Nhà cung cấp)**: Quản lý thông tin liên hệ, tổng doanh số tích lũy và lịch sử giao dịch.
- **Báo cáo & Tổng quan Hiệu năng cao (`GET /api/dashboard/summary`)**: Tích hợp API tổng hợp trực tiếp trên Microsoft SQL Server (~3–5 KB mỗi lần gọi), hiển thị ngay doanh thu, công nợ, đơn chờ, giá trị vốn kho, biểu đồ 7 ngày và Top 8 cảnh báo (cận hạn/tồn thấp/đơn nợ) mà không tải toàn bộ dữ liệu thô.
- **Phân trang, Lọc & Tìm kiếm Server-side (`/api/.../paged` + Infinite Scroll)**: Tất cả 7 màn hình danh sách (`Products`, `Orders`, `InventoryVouchers`, `InventoryTransactions`, `Customers`, `Suppliers`, `AuditLogs`) hỗ trợ truy vấn SQL Server `OFFSET ... FETCH` với giới hạn `[1..100]` bản ghi/trang, non-clustered indexes, Web Pagination Bar (`renderPaginationBar` + debounce 300ms) và Flutter Infinite Scroll ở ngưỡng 85% (`PaginatedNotifierBase` + debounce 350ms), đồng thời giữ nguyên 100% endpoint mảng JSON cũ.
- **Trợ lý AI KhoXR (Gemini)**: Hỏi đáp dữ liệu kho, đơn hàng, công nợ theo thời gian thực qua REST API bảo mật (ẩn khóa API khi trả về client).
- **Báo cáo Email Tự động (AI + Gmail SMTP)**: Tự động tổng hợp doanh thu thực thu, đơn hàng, tồn kho, sản phẩm bán chạy, cảnh báo sắp hết tồn & lô hàng cận hạn <= 30 ngày kèm nhận định điều hành AI (qua `ILlmGatewayService`, tự động fallback SQL khi chưa có LLM Key) để gửi qua Gmail SMTP theo lịch **Hàng ngày** hoặc **Hàng tuần (Chủ nhật)** hoặc gửi ngay qua `EmailReportsController` (`/api/email-reports/*`), hỗ trợ cấu hình trực quan trên cả Web Admin và Flutter Mobile (`EmailReportConfigSheet`).
- **Hệ thống Contextual AI Copilot Đa Phân Hệ (9 Phân hệ)**: Tích hợp thanh AI Copilot hợp nhất (`.khoxr-copilot-bar` trên Web & `AiCopilotSheet` trên Flutter) phủ toàn bộ **9 phân hệ**: *Tổng quan (Dashboard)*, *Sản phẩm (kèm 1-Click Auto-Fill & Cố vấn xả tồn)*, *Danh mục*, *Xuất - Nhập - Tồn (kèm 1-Click Lập nháp Phiếu Nhập)*, *Đơn hàng (kèm Gợi ý bán kèm Cart Upsell & CSKH)*, *Khách hàng (RFM)*, *Nhà cung cấp (Scorecard & Soạn PO)*, *Báo cáo Tài chính (Đọc biểu đồ & Dự báo)* và *An ninh Nhật ký (chỉ Admin)*. Bấm nút **`🔑 API AI`** ngay trên thanh Copilot để cấu hình Provider, Model và API Key (tự động dùng bộ phân tích định lượng SQL Server khi chưa nhập API Key).
- **Mobile nâng cao**: Quét Barcode/QR bằng camera, mở khóa sinh trắc học (vân tay/FaceID), đăng nhập Google hoặc Email/Mật khẩu, hộp thoại đổi IP Server linh hoạt.
- **Nhật ký kiểm toán (Audit Log)**: Tự động ghi lại toàn bộ thao tác nhạy cảm (tạo/hủy/xóa đơn, quản lý người dùng, cập nhật cấu hình AI).

---

## Sơ đồ kiến trúc hệ thống

```mermaid
flowchart LR
    subgraph Clients["Tầng Giao Diện (Clients)"]
        Flutter["Flutter Mobile App\n(Riverpod + Repositories)"]
        Web["Web Admin Portal\n(ES Modules + Chart.js)"]
    end

    subgraph Backend["KhoBackend (ASP.NET Core 8)"]
        API["REST API Controllers\n(JWT + RBAC)"]
        Services["Service Layer\n(Order, Inventory, Auth, Report, AI, Audit)"]
        EF["AppDbContext\n(EF Core + Transactions)"]
    end

    subgraph External["Dữ liệu & Dịch vụ ngoài"]
        DB[("Microsoft SQL Server")]
        AI["Google Gemini API"]
    end

    Flutter <-->|"HTTPS / JSON + JWT"| API
    Web <-->|"Fetch API / JSON + JWT"| API
    API --> Services
    Services --> EF
    EF <--> DB
    Services <-->|"REST"| AI
```

### Cơ chế Chống Overselling & Kiểm soát Đồng thời (SQL Server `UPDLOCK, ROWLOCK` + Deterministic Lock Ordering + `RowVersion` + `CHECK >= 0`)
- **Khóa dòng chủ động (`StockLockHelper`)**: Mọi thao tác cộng/trừ tồn kho (`OrderService`, `InventoryService`, `ProductService`) đều khóa trước bản ghi theo thứ tự xác định (`Order` -> `Customer` -> `Products` sắp theo `Id` tăng dần) bằng `SELECT * FROM [Products] WITH (UPDLOCK, ROWLOCK)` dưới mức cô lập `ReadCommitted` để tuần tự hóa tranh chấp cùng mã hàng và loại bỏ Deadlock AB-BA.
- **Trừ tồn cứng & Cộng dồn dòng trùng**: Cộng dồn tổng số lượng theo từng `ProductId` trước khi kiểm tra tồn kho và trừ tồn ngay khi lập đơn (kể cả đơn `PENDING`), kết hợp khóa dòng `Order` chống hoàn kho kép (Double-Refund Race) khi hủy/xóa đơn.
- **Chốt chặn tầng Database**: `Product.RowVersion` (`[Timestamp]` / `IsRowVersion()`) chặn ghi đè đồng thời và `CHECK CONSTRAINT` (`CK_Products_Stock_NonNegative`: `[StockQuantity] >= 0`) bảo vệ tuyệt đối không bao giờ âm kho.

### Kiến trúc Tối ưu Quy mô lớn (`GET /api/dashboard/summary` & Server-side Pagination `/api/.../paged`)
- **Dashboard Summary Aggregation (`GET /api/dashboard/summary`)**: `DashboardService` tính KPI tài chính bằng `decimal(18,2)` với `.AsNoTracking()` trực tiếp trên SQL Server (`fromDate`/`toDate`), trả về đúng 1 JSON nhỏ gọn kèm Top 8 mặt hàng cần chú ý, giúp Dashboard trên cả Web và Flutter tải tức thì ngay cả với 50.000+ sản phẩm & 100.000+ đơn hàng.
- **Server-side Pagination & Indexing (`/api/.../paged`)**: Toàn bộ truy vấn phân trang kẹp `PageSize` trong `[1..100]`, tính `Summary` tổng hợp tại SQL Server trước khi `.Skip((page - 1) * pageSize).Take(pageSize)` với thứ tự sắp xếp xác định (tie-breaker theo `Id`), được tăng tốc bởi các non-clustered indexes (`IX_Products_Sku`, `IX_Products_Name`, `IX_Products_CreatedAt`, `IX_InventoryVouchers_VoucherDate_Type`, `IX_InventoryTransactions_TransactionDate_Type`, `IX_AuditLogs_CreatedAt`). Web Portal dùng `renderPaginationBar` + debounce `300ms`; Flutter Mobile dùng `PaginatedNotifierBase` (Riverpod `AsyncNotifier`, chống gọi trùng trang, khử trùng theo `Id`, tự động tải ở mức cuộn `85%`) + debounce `350ms`.

### Kiến trúc Sổ cái Thanh toán, Máy Trạng thái & Bảo mật Triển khai
- **Sổ cái Thanh toán Bất biến (`OrderPayments`) & Máy Trạng thái (`OrderStateMachine`)**: `Order.PaidAmount` luôn được tính từ tổng các bút toán `OrderPayments`; mọi phiếu thu bổ sung đi qua `POST /api/Orders/{id}/payments` với khóa dòng SQL Server `UPDLOCK, ROWLOCK` (chặn thu lố tổng đơn, hoàn tiền âm chỉ cho `Admin`/`Manager`). `OrderStateMachine` khóa mọi chiều chuyển trạng thái lùi hoặc sửa đổi trên `COMPLETED`/`CANCELLED`; `ExpiredOrderHoldReleaseWorker` tự động hủy đơn `PENDING` quá hạn giữ hàng chưa thanh toán (`HoldExpiresAt`) và hoàn tồn với `ReferenceType = "EXPIRED_HOLD"`.
- **Bảo mật Xác thực, Upload & Mạng Proxy**: Google Login bắt buộc `EmailVerified == true` và tài khoản đã tồn tại & đang hoạt động trong `Users`; khóa tài khoản 15 phút sau 5 lần sai mật khẩu (`429`); thu hồi JWT tức thì bằng `TokenVersion` (`POST /api/Auth/logout-all`) & đổi quyền/khóa user; xác thực Magic Bytes ảnh upload tối đa 5MB (`FileUploadService`); cấu hình `Networking:TrustedProxies` / `TrustedNetworks` (`ForwardLimit = 1`) chống giả mạo `X-Forwarded-For`; che PII (`PiiMasker` qua `AiSecurity:AnonymizePiiBeforeExternalCall`) trước khi gọi LLM ngoài; và phân quyền RBAC chi tiết (`Admin`, `Manager`, `WarehouseStaff`, `SalesStaff`, `Employee`).
- **Tối ưu Truy vấn & Khởi động Fail-Fast**: Loại bỏ hoàn toàn `.ToLower()`/`.ToUpper()` trong EF LINQ để tận dụng Index Seek SQL Server; tách gọn service theo module (`Services/Implementations/Orders/`, `Inventory/`, `Chat/`, `Copilot/Modules/`); `Program.cs` fail-fast khi lỗi Migration/Seed và `GET /health/ready` kiểm tra pending migrations (`503` nếu DB chưa đồng bộ).

```text
kho/
├── KhoBackend/                  # Backend ASP.NET Core 8 & Web Admin
│   ├── Controllers/             # Thin API Controllers
│   ├── Services/                # Interfaces/ & Implementations/ (Orders/, Inventory/, Chat/, Copilot/Modules/)
│   ├── DTOs/                    # Auth, Catalog, Inventory, Orders, Partners, Reports, Chat, Common
│   ├── Data/
│   │   ├── AppDbContext.cs
│   │   ├── DbInitializer.cs     # Khởi tạo migration & nạp SeedData JSON idempotent
│   │   └── SeedData/            # users.json, products.json, categories.json, ...
│   ├── Models/                  # Thực thể EF Core
│   ├── Helpers/                 # PasswordHelper (PBKDF2), DtoMapper, StockLockHelper (UPDLOCK, ROWLOCK)
│   ├── wwwroot/                 # Web Portal (index.html, app.js, css/, js/modules/)
│   ├── appsettings.json         # Cấu hình mặc định (không chứa khóa bí mật)
│   ├── appsettings.Example.json # Tệp mẫu cấu hình môi trường
│   └── KhoBackend.sln
├── KhoBackend.Tests/            # Bộ kiểm thử Backend (xUnit + SQL Server Isolated Test DB)
├── lib/                         # Ứng dụng Flutter Mobile (vn.tri319.kho)
│   ├── core/                    # ApiClient, ApiConstants, AppTheme, GlassWidgets, PdfInvoiceService
│   ├── data/                    # Models & Repositories
│   └── features/                # Auth, Dashboard, Products, Inventory, Orders, Partners, Reports, Chat
├── test/                        # Bộ kiểm thử Flutter (models/, repositories/, widgets/)
├── assets/
│   ├── fonts/                   # Bộ font Roboto OFL (Regular, Bold, Italic)
│   └── logo/
├── scripts/                     # Script hỗ trợ ADB reverse & tunnel
├── TuDongKetNoiAdb.bat          # Kết nối thiết bị Android qua USB (adb reverse)
└── KetNoiTuXa_KhongDay.bat      # Kết nối không dây qua Cloudflare Tunnel
```

---

## Hướng dẫn cài đặt & chạy Backend

### 1. Cấu hình môi trường & Bảo mật
1. Sao chép `KhoBackend/appsettings.Example.json` thành `KhoBackend/appsettings.Development.json` (khi phát triển) hoặc `KhoBackend/appsettings.Production.json` (khi triển khai).
2. Điền chuỗi kết nối Microsoft SQL Server (`ConnectionStrings:DefaultConnection`).
3. Thiết lập các biến môi trường bắt buộc (đã có mẫu dev trong `KhoBackend/Properties/launchSettings.json`):
   - `JWT_SECRET_KEY`: Khóa ký JWT (tối thiểu 32 ký tự; backend sẽ fail-fast nếu thiếu).
   - `KHO_BOOTSTRAP_ADMIN_USER` & `KHO_BOOTSTRAP_ADMIN_PASSWORD` (tối thiểu 8 ký tự): Tự động tạo tài khoản Admin đầu tiên nếu bảng `Users` đang trống.
4. Đăng ký công khai `/api/Auth/Register` đã được khóa (`403`); tài khoản mới do Admin tạo và phân quyền trong mục Quản lý người dùng. Đăng nhập áp dụng Rate Limit 5 lần/phút theo IP (`429 Too Many Requests`).
5. Web Portal sử dụng `HttpOnly; SameSite=Strict` Cookie (`kho_jwt`) và `escapeHtml` chống XSS; Flutter Mobile lưu JWT bằng `flutter_secure_storage` và chặn HTTP không mã hóa ở bản Release.

### 2. Migration & Seed Data (Microsoft SQL Server)
- Đảm bảo **Microsoft SQL Server** (ví dụ `localhost\SQLEXPRESS`) đang chạy. Có thể cập nhật database thủ công qua EF Core CLI:
  ```bash
  dotnet ef database update --project KhoBackend/KhoBackend.csproj
  ```
- `DbInitializer.InitializeAsync` tự động chạy `Database.MigrateAsync()` khi khởi động.
- Tài khoản Admin khởi tạo được bảo đảm tồn tại nếu bảng `Users` trống.
- Dữ liệu mẫu trong `KhoBackend/Data/SeedData/*.json` **chỉ được nạp** khi ở môi trường `Development`, khi `"SeedDemoData": true` hoặc truyền cờ `--seed` / `--reseed`.
- Để nạp lại dữ liệu mẫu thủ công từ CLI:
  ```bash
  dotnet run --project KhoBackend/KhoBackend.csproj -- --seed-only
  ```

### 3. Chạy API Server
```bash
dotnet run --project KhoBackend/KhoBackend.csproj
```
Mặc định server lắng nghe tại `http://0.0.0.0:5187` (Web Portal tại `/` và Swagger UI ở môi trường Development tại `/swagger`).

---

## Hướng dẫn chạy Flutter Mobile & Kết nối thiết bị thật

### 1. Cài đặt thư viện & chạy ứng dụng
```bash
flutter pub get
flutter run
```

### 2. Kết nối điện thoại Android thật với Backend nội bộ
- **Qua cáp USB (khuyên dùng khi dev)**:
  - Chạy `TuDongKetNoiAdb.bat` (hoặc `scripts/keep_adb_reverse.ps1` để tự động giữ kết nối `adb reverse tcp:5187 tcp:5187` khi cắm lại cáp).
  - Trên app, giữ địa chỉ mặc định `http://127.0.0.1:5187`.
- **Qua mạng Wi-Fi / 4G từ xa**:
  - Chạy `KetNoiTuXa_KhongDay.bat` để mở tunnel HTTPS công khai trỏ vào cổng `5187`.
  - Hoặc mở **biểu tượng cấu hình Server** ngay trên màn hình Đăng nhập trong app Flutter để nhập IP LAN (ví dụ `http://192.168.1.x:5187`) hoặc URL tunnel.

---

## Triển khai Thực tế (Docker Compose, Nginx, Backup SQL Server & Build Release APK)

### 1. Chạy toàn hệ thống bằng Docker Compose + Nginx Reverse Proxy
1. Sao chép `.env.example` thành `.env` và điền đầy đủ `SA_PASSWORD`, `JWT_SECRET_KEY` (tối thiểu 32 ký tự), `KHO_BOOTSTRAP_ADMIN_USER`, `KHO_BOOTSTRAP_ADMIN_PASSWORD`:
   ```bash
   cp .env.example .env
   docker compose up -d --build
   ```
2. Hệ thống tự động khởi chạy 3 service:
   - `sqlserver` (SQL Server 2022 với persistent volume `sqlserver_data` + healthcheck).
   - `khobackend` (ASP.NET Core 8 với persistent volumes `uploads_data`, `logs_data`, `dataprotection_keys` tại `/app/keys`).
   - `nginx` (`deploy/nginx.conf` cho phép upload 15MB, truyền `X-Forwarded-For`/`X-Forwarded-Proto`, bật nén Gzip).
3. Kiểm tra tình trạng hệ thống, Giám sát OpenTelemetry & Prometheus (`/metrics`):
   - `GET /health` -> `200 OK` (tiến trình sống).
   - `GET /health/ready` -> `200 OK` (xác nhận kết nối thực tế tới SQL Server và không còn pending migration, trả `503` nếu lỗi DB/schema).
   - `GET /metrics` -> Xuất định dạng Prometheus (`text/plain; version=0.0.4`) chứa `khoxr_orders_created_total`, `khoxr_orders_returned_total`, `khoxr_stock_lock_conflicts_total`, `khoxr_auth_failures_total`, `khoxr_token_reuse_alerts_total`, `khoxr_idempotency_hits_total`, histogram `khoxr_http_request_duration_ms` và `khoxr_ai_gateway_duration_ms`. Bảo vệ bắt buộc bằng JWT Role `Admin` hoặc header `X-Metrics-Key` khớp `Metrics:ScrapeApiKey` (mẫu cấu hình Prometheus tại `deploy/prometheus.yml`).

### Kiến trúc Enterprise Multi-Node, Bảo mật & Lưu trữ Đám mây
- **Rotating Refresh Tokens + Reuse Detection**: Refresh Token lưu mã băm `SHA-256` trong SQL Server; xoay vòng mỗi lần refresh và tự động thu hồi toàn bộ chuỗi phiên (`FamilyId`) + tăng `TokenVersion` ngay lập tức nếu phát hiện dùng lại token cũ. Hỗ trợ quản lý phiên từng thiết bị qua `/api/Auth/sessions`.
- **Chống trùng giao dịch (`Idempotency-Key`)**: Filter `[IdempotentEndpoint]` dùng bảng SQL Server `IdempotencyRecords` khóa giao dịch trùng lặp khi mạng chập chờn và trả `422` nếu đổi payload trên cùng khóa.
- **Distributed Cache (`IDistributedCache`) & Migration Lock (`sp_getapplock`)**: Hỗ trợ chuyển `Cache:Provider` sang `"Redis"` khi chạy đa container và tuần tự hóa `Database.MigrateAsync()` giữa nhiều node bằng SQL Server `sp_getapplock`.
- **Hoàn trả hàng từng phần (`OrderReturns`) & Quản lý Lô/Hạn sử dụng (`ProductBatches` FEFO)**: Hoàn trả từng phần tự động kết chuyển giảm trừ đơn / hoàn tiền âm vào sổ cái `OrderPayments`; xuất kho tự động trừ các lô còn hạn sớm nhất (FEFO).
- **Trừu tượng hóa Lưu trữ Ảnh (`IFileStorageProvider`) & Chống Pixel Bomb**: Cấu hình `Storage:Provider = "Local" | "S3"` (AWS S3 / Cloudflare R2 / MinIO qua chữ ký AWS SigV4 chuẩn); tự động chặn ảnh vượt `8000x8000 px` / `25 MP` và giới hạn tốc độ `"upload_quota"`.
- **Quản trị CSDL (EF Core Migrations Single Source of Truth)**: Mọi bảng, chỉ mục và ràng buộc `CHECK` được quản lý duy nhất qua `AppDbContext` + 16 EF Core Migrations (gồm `AddAutomatedEmailReports`, `AddFacebookAutoPosting` và `AddMessengerAutoClosing`; đã loại bỏ hoàn toàn runtime schema patch); khởi động ứng dụng bọc khóa phân tán `sp_getapplock`.
- **Cổng AI Hợp nhất (`LlmGatewayService`)**: Mọi luồng AI Chat, AI Copilot, Báo cáo Email AI, AI Copywriter Fanpage và AI Chốt đơn Messenger đều đi qua một cổng duy nhất tích hợp Retry có kiểm soát (`429`/`502`/`503`/`504` theo Exponential Backoff + `Retry-After`), che PII bắt buộc (`PiiMasker`), đo token/chi phí (`khoxr_ai_tokens_total`, `khoxr_ai_estimated_cost_usd`) và tự động chuyển fallback định lượng/mẫu chuẩn khi vượt `AiSecurity:DailyTokenBudget`.
- **Trung tâm Cấu hình AI & Tự động hóa Hợp nhất**: Gom quản lý **API Gemini**, **Báo cáo Email Tự động (AI + Gmail SMTP)**, **Tự động đăng Fanpage Facebook** và **AI Trợ lý Chốt đơn Messenger** vào 1 giao diện 3 tab thống nhất trên Web Admin (`views/users.html` + `users.js` + `facebook_posts.js` + `messenger.js`) và Flutter Mobile (`AiAndAutomationHubSheet`).
- **Báo cáo Email Tự động (AI + Gmail SMTP)**: `EmailReportsController` (`/api/email-reports/config`, `/api/email-reports/send-now` với `[EnableRateLimiting("ai_quota")]`, `/api/email-reports/logs`) phân quyền `Admin`/`Manager` (chỉ `Admin` đổi được thông tin SMTP & App Password); `EmailAppPasswordProtector` xóa khoảng trắng thừa và mã hóa App Password bằng `IDataProtectionProvider` (`DP1:`, không trả về API); `AiEmailReportService` & `SmtpEmailSenderService` sinh HTML table inline CSS bọc `WebUtility.HtmlEncode`; `ScheduledEmailReportWorker` dùng khóa phân tán SQL Server `sp_getapplock` (`@Resource = 'KhoXR_EmailReport_Lock'`) kết hợp `LastSentDateLocal` theo múi giờ `Asia/Ho_Chi_Minh` để bảo đảm mỗi ngày chỉ gửi đúng 1 lần khi chạy đa container.
- **AI Tự động Soạn Bài & Đăng Fanpage Facebook (Meta Graph API)**: `FacebookPostsController` (`/api/facebook/config`, `verify-connection`, `generate-draft`, `publish`, `logs`) bảo vệ `Admin`/`Manager` (chỉ `Admin` đổi Page ID / Token; mã hóa Token bằng `FacebookPageTokenProtector` tiền tố `DP1:`); `FacebookGraphClient` đọc ảnh trực tiếp qua `IFileStorageProvider.OpenReadAsync` upload multipart lên `/photos` (hoặc `/feed` nếu không có ảnh); `AiFacebookPostService` & `ScheduledFacebookPostWorker` (khóa phân tán `sp_getapplock` `@Resource = 'KhoXR_FacebookPost_Lock'`) ưu tiên sản phẩm/lô cận hạn `<= 30 ngày` và hàng mới về trong 3 ngày (cooldown 7 ngày), đồng bộ thao tác **AI Đăng FB** ngay trên từng thẻ sản phẩm ở Web & Flutter (`ProductFacebookPostSheet`).
- **AI Trợ lý Tư vấn & Chốt đơn Tự động qua Facebook Messenger**: `MessengerController` (`/api/messenger/webhook` GET xác thực `hub.verify_token` & POST kiểm tra `X-Hub-Signature-256` bằng `HMACSHA256` + `CryptographicOperations.FixedTimeEquals`, đẩy qua `MessengerWebhookQueue`/`MessengerWebhookWorker`, cộng `/api/messenger/conversations`, `toggle-bot`, `simulate`); `AiMessengerSalesService` bảo vệ chống trùng tin nhắn qua Filtered Unique Index `IX_MessengerMessageLogs_FacebookMid`, phát hiện `is_echo` từ nhân viên để tự động bật `IsBotPausedForHuman = true`, kết hợp `ILlmGatewayService` với trích xuất SĐT gốc từ SQL Server để tự tạo `Customer` + `Order` (`PENDING`, giữ hàng theo `MessengerOrderHoldMinutes`), phản hồi qua `FacebookGraphClient.SendMessengerTextAsync` (tự tách tin `> 1900` ký tự) và đồng bộ giao diện cấu hình + mô phỏng + quản lý hội thoại ngay trong Tab 3 trên Web Admin (`messenger.js`) và Flutter Mobile (`AiAndAutomationHubSheet`).
- **Cấu trúc Pipeline Mô-đun (`KhoBackend/Extensions/`)**: `Program.cs` tinh gọn (< 40 dòng), phân tách rõ `PersistenceServiceExtensions`, `SecurityAndAuthExtensions`, `ApplicationServicesExtensions`, `ObservabilityAndWebExtensions` và `DatabaseStartupExtensions`.
- **Web Admin Native ES Modules (`KhoBackend/wwwroot/`)**: `index.html` gọn nhẹ (< 12 KB) nạp song song 12 HTML View Partials (`wwwroot/views/`) qua `view_loader.js`; các phân hệ lớn (`orders`, `products`, `inventory`) được chia nhỏ theo sub-module; kiểm thử tự động bằng `node --test web-tests/*.test.mjs`.
- **Flutter PDF Builders (`lib/core/services/pdf/`)**: Tách gọn `pdf_invoice_service.dart` thành facade mỏng điều phối `PdfDocumentTheme`, `OrderInvoicePdfBuilder`, `InventoryVoucherPdfBuilder` và `ReportPdfBuilder`, kèm bộ unit test sinh PDF thực tế.
- **OpenTelemetry, Prometheus `/metrics` & Keyset Seek**: Thu thập metrics thời gian thực qua `KhoTelemetry`, bảo vệ `/metrics` bằng Role `Admin` hoặc `X-Metrics-Key`, hỗ trợ Keyset Cursor Pagination (`AfterId`/`CursorDate`) cho `/api/Products/paged` và `/api/Orders/paged`.

### 2. Sao lưu & Xác minh SQL Server Tự động
- **Windows Server / Task Scheduler**:
  ```powershell
  .\scripts\backup_sqlserver.ps1 -ServerInstance "localhost\SQLEXPRESS" -DatabaseName "KhoAppDB" -BackupDir "D:\Backups\KhoXR" -RetentionDays 14
  ```
- **Linux VPS / Cron cùng Docker**:
  ```bash
  chmod +x scripts/backup_sqlserver.sh
  ./scripts/backup_sqlserver.sh
  ```
  Cả hai script đều thực hiện `BACKUP DATABASE ... WITH CHECKSUM`, chạy `RESTORE VERIFYONLY` và tự động dọn các file `.bak` cũ quá 14 ngày.

### 3. Ký số & Build Android Release APK
1. Tạo keystore chuẩn bằng `keytool`, sau đó sao chép `android/key.properties.example` thành `android/key.properties` và điền thông tin keystore (hoặc cấu hình CI qua biến môi trường `KHO_KEYSTORE_PATH`, `KHO_KEYSTORE_PASSWORD`, `KHO_KEY_ALIAS`, `KHO_KEY_PASSWORD`).
2. Biên dịch bản Release (bắt buộc có `android/key.properties` hoặc các biến môi trường `KHO_KEYSTORE_*`; bản Release sẽ từ chối ký bằng debug keystore):
   ```bash
   flutter build apk --release
   ```

---

## Hướng dẫn chạy Kiểm thử Tự động

### Backend (.NET xUnit + SQL Server Isolated Test DB)
Bộ test tự động tạo database tạm `KhoDb_Test_<Guid>`, chạy toàn bộ Migration SQL Server và xóa sạch sau khi chạy xong (có thể ghi đè chuỗi kết nối bằng biến môi trường `KHO_TEST_SQLSERVER`):
- Sau khi chỉnh sửa Backend/Flutter hoặc push PR, GitHub Actions CI (`.github/workflows/ci.yml`) tự động chạy test SQL Server + Flutter kèm thu thập **Code Coverage** (`XPlat Code Coverage` và `flutter test --coverage`).
```bash
dotnet build KhoBackend/KhoBackend.sln
dotnet test KhoBackend/KhoBackend.sln
```

### Web Admin (DOM Integrity, Security & Flow Tests)
```bash
node --test web-tests/*.test.mjs
```

### Kiểm thử Chịu tải (Load & Concurrency Stress Test với k6)
```bash
k6 run -e BASE_URL=https://localhost:5001 -e EMAIL=admin@khoxr.local -e PASSWORD=YourPassword123! scripts/load-tests/khoxr_k6_stress.js
```

### Flutter (Unit Tests, Repository Mock Tests & Widget Tests)
```bash
flutter analyze --no-fatal-infos
flutter test --coverage
```
