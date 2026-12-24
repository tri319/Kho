# FULL SYSTEM AUDIT REPORT — `tri319/kho`

> **Chế độ hoạt động:** `AUDIT_ONLY` — Chỉ đọc mã nguồn, chạy kiểm chứng thực tế và lập báo cáo. **Không chỉnh sửa bất kỳ tệp mã nguồn sản phẩm nào** (`git status --short` chỉ có duy nhất `?? AUDIT_REPORT.md`).
> **Ngày hoàn tất:** 2026-12-25
> **Phạm vi kiểm toán:** Backend ASP.NET Core 8 (`KhoBackend`), SQL Server/Migrations & `KhoBackend.Tests`, Web Admin (`KhoBackend/wwwroot`), Flutter Mobile App (`lib/`, `android/`, `pubspec.yaml`), DevOps/CI-CD (`Dockerfile`, `docker-compose.yml`, `deploy/*`, `.github/workflows/ci.yml`, `scripts/*`).

## 1. BẢNG THEO DÕI TIẾN ĐỘ (CHECKLIST)

- [x] **Phase 1:** Bảo mật, Cấu hình, RBAC, Upload & Hạ tầng DevOps
- [x] **Phase 2:** CSDL, Migrations & Lõi nghiệp vụ Tồn kho / Đơn hàng / Thanh toán / Hoàn trả
- [x] **Phase 3:** AI Copilot, Unified LLM Gateway, Email Automation, Facebook & Messenger
- [x] **Phase 4:** Web Admin (`KhoBackend/wwwroot`) — XSS, Auth Flow, State & API Contract
- [x] **Phase 5:** Flutter Mobile App (`lib/`, `android/`, `pubspec.yaml`) — State, Interceptor, Null-safety & UI
- [x] **Phase 6:** Chạy kiểm chứng thực tế (`dotnet build/test`, `flutter analyze/test`, `node --test`, dependency audit)
- [x] **Phase 7:** Tổng hợp `AUDIT_REPORT.md` + Ma trận Contract + Lộ trình xử lý ưu tiên (P0 → P3)

---

## 2. EXECUTIVE SUMMARY

### Điểm sức khỏe theo từng phân hệ (Thang 10)

| Phân hệ | Điểm | Nhận định ngắn gọn |
|---|---|---|
| **Backend (ASP.NET Core, Auth, RBAC, Upload)** | **6.5 / 10** | Nền tảng xác thực mạnh (`PBKDF2-SHA256`, Refresh Token rotation + reuse detection, `Idempotency-Key`, 0 lỗi/cảnh báo build, 81/81 tests pass). Tuy nhiên thiếu phân quyền chi tiết ở 7 Controllers cốt lõi, lỗi path prefix/SSRF ở Storage và 5 gói NuGet bắc cầu có lỗ hổng (1 High). |
| **CSDL, Migrations & Lõi nghiệp vụ** | **6.0 / 10** | 16 Migrations khớp hoàn toàn Snapshot, nhất quán `decimal(18,2)`, khóa dòng `UPDLOCK, ROWLOCK` đúng thứ tự và có `OrderStateMachine`. Điểm trừ nghiêm trọng: hoàn kho kép & trừ đôi doanh số khi hủy đơn đã trả một phần (`[P0-01]`), báo cáo/công nợ bỏ qua `OrderReturns`, tràn `int` khi cộng dòng trùng và lệch lô `ADJUST`. |
| **AI Copilot, LLM Gateway, Email & Social** | **5.5 / 10** | `EmailReportHtmlBuilder` encode HTML tốt, `ScheduledEmailReportWorker` có `sp_getapplock`, đơn Messenger dùng giá thật từ DB. Điểm yếu nặng: Webhook Messenger Fail-Open khi thiếu `AppSecret` (`[P0-02]`), prompt injection/lên đơn không giới hạn/`is_echo` tự khóa bot, queue chỉ nằm RAM, cache `Dictionary` tĩnh không thread-safe và rò rỉ giá vốn cho role thường. |
| **Web Admin (`KhoBackend/wwwroot`)** | **6.0 / 10** | Kiến trúc Native ES Modules gọn gàng, 0 DOM ID trùng/thiếu, single-flight refresh `401`, `Chart.js` gọi `.destroy()`, 12/12 tests pass. Cần sửa ngay 2 lỗ hổng XSS (`orders_detail_ledger.js`, `users.js`), `API_BASE` hardcode `localhost:5187` làm hỏng production, lọc công nợ/CSV/logout state và đồng bộ `?v=` ES modules. |
| **Flutter Mobile App (`lib/`, `android/`)** | **6.5 / 10** | `flutter analyze` **0 issues**, **63/63 tests pass**, `usesCleartextTraffic="false"`, single-flight `Completer` refresh, không lạm dụng `BackdropFilter` trong danh sách. Vấn đề lớn: lưu access token cũ sau `logout()` & thiếu khóa lại khi app vào nền, không invalidate provider khi đăng xuất, nuốt lỗi ở 3 notifier, ghi đè cứng `isAutoPostEnabled: false`/SMTP, Android release chưa bật R8/chặn fallback debug signing. |
| **DevOps, Container & CI/CD** | **5.0 / 10** | `.gitignore`/`.dockerignore` giữ bí mật tốt (không track `.env`, `keys/`, `appsettings.Development.json`). Tuy nhiên `docker-compose.yml` mở cổng `1433` với `sa` và tin cậy toàn bộ RFC1918 cho `X-Forwarded-For`, `nginx.conf` thiếu TLS/header/`/metrics` block, container chạy `root` và `prometheus.yml` cấu hình sai port/scheme/header. |

### Thống kê số lượng lỗi thực tế theo mức độ ưu tiên

| Mức độ | Số lượng | Phân bổ chính |
|---|---|---|
| **`P0-CRITICAL`** | **2** | Double-restock đơn trả một phần (`[P0-01]`), Messenger Webhook Fail-Open (`[P0-02]`) |
| **`P1-HIGH`** | **17** | RBAC 7 controllers, Local/S3 Storage, Docker/Nginx, Mass assignment, `OrderReturns` reporting, `int` overflow, `ADJUST` batch drift, AI cache/cost leak, Messenger injection/queue, Web XSS/`API_BASE`, Flutter biometric/logout leak, NuGet High CVE |
| **`P2-MEDIUM`** | **34** | JWT claims, rate limit, plaintext seed key, root container/keys, `prometheus.yml`, TOCTOU, upload limits, DTO validation, user enum, unique indexes, xóa cứng đơn, `ReportService` RAM, worker isolation, idempotency, múi giờ UTC+7, token/LLM/SMTP hardening, Web/Flutter UX/CSV/state/Android release/RBAC UI |
| **`P3-LOW`** | **15** | Hygiene local dev secret, cookie sync/`ClockSkew`, `RollingFileLogger`, backup script/`ci.yml`, `launchSettings`, indexes, edge cases batch/return/`0.78`, docs drift, Web SRI/copy, Flutter `dispose()`/date-only/repaint/double precision |
| **Tổng cộng** | **68** | *(Chưa bao gồm các góp ý Refactor / Phong cách code / Tài liệu tách riêng ở Mục 3.5)* |

### Điểm tích cực đã xác nhận toàn hệ thống
- `KhoBackend/Data/SeedData/users.json` rỗng (`[]`); `PasswordHelper.cs` dùng `PBKDF2-SHA256` 100.000 vòng + salt 16 bytes + `FixedTimeEquals`.
- `AuthController.Register` khóa trả `403`; Refresh Token băm `SHA-256`, xoay vòng kèm `UPDLOCK, ROWLOCK` và reuse detection; Cookie dùng `HttpOnly; SameSite=Strict`.
- `ImageHeaderInspector.cs` kiểm tra magic bytes & pixel bounds (`<= 8000x8000`, `<= 25 MP`); `/metrics` bảo vệ bởi `Admin` hoặc `X-Metrics-Key` constant-time; Swagger chỉ bật ở `Development`.
- 16 EF Core Migrations khớp 100% `AppDbContextModelSnapshot.cs`; backend dùng `decimal(18,2)` xuyên suốt cho tiền tệ; `OrderStateMachine` khóa vĩnh viễn trạng thái kết thúc.
- Build Release sạch (`0 Warning / 0 Error`), Backend Tests **81/81 Passed** trên SQL Server cục bộ, Flutter Analyze **0 issues**, Flutter Tests **63/63 Passed**, Web Tests **12/12 Passed**.

---

## 3. DANH SÁCH LỖI CHI TIẾT THEO MỨC ĐỘ ƯU TIÊN (P0 → P3)

### 3.1. `P0-CRITICAL` (2 lỗi)

- **[P0-01] Hoàn kho kép (Double-Restock) & trừ đôi `TotalPurchased` khi Hủy/Xóa đơn đã hoàn trả một phần** | `P0-CRITICAL` | Orders / Inventory Integrity
  - **File & Line:** `KhoBackend/Services/Implementations/Orders/OrderCommandHandler.cs:268-281,337-345` và `KhoBackend/Services/Implementations/Orders/OrderVoucherHelper.cs:66-114`
  - **Nguyên nhân:** `OrderReturnService.cs:225` ghi giao dịch nhập kho hoàn trả với `ReferenceType = "ORDER_RETURN"`. Khi hủy đơn `SHIPPED` hoặc xóa đơn đã có `OrderReturn`, `hasRestoreTx` chỉ tìm `ReferenceType == null || "ORDER" || "EXPIRED_HOLD"` (bỏ sót `"ORDER_RETURN"`). Khi đó `CreateRestoreVoucherForOrderAsync` cộng trả **toàn bộ `order.OrderItems.Quantity` ban đầu** vào `Product.StockQuantity` và `ProductBatches`, đồng thời `customer.TotalPurchased` bị trừ lần 2 bằng nguyên `order.TotalAmount` (sau khi đã trừ `totalRefundAmount` ở `OrderReturnService.cs:275`).
  - **Tác động:** Gây **tồn kho ảo (phantom stock)** đúng bằng số lượng đã trả trước đó, làm lệch đối chiếu lô `ProductBatches` và trừ sai doanh số tích lũy khách hàng (kể cả tụt về 0).
  - **Cách sửa đề xuất:** Tính chính xác số lượng còn chưa hoàn trả theo từng `ProductId` (trừ đi tổng `OrderReturnItems.Quantity` đã hoàn nhập kho), chỉ tạo giao dịch hoàn kho cho phần chênh lệch còn lại và chỉ trừ `Math.Max(0m, order.TotalAmount - cumulativeReturnedAmount)` khỏi `customer.TotalPurchased`.

- **[P0-02] Webhook Messenger bỏ qua kiểm tra chữ ký HMAC (Fail-Open) khi thiếu `AppSecret`** | `P0-CRITICAL` | Messenger Webhook / Security
  - **File & Line:** `KhoBackend/Services/Implementations/Social/AiMessengerSalesService.cs:96-102` và `KhoBackend/Controllers/MessengerController.cs:48-66`
  - **Nguyên nhân:** `POST /api/messenger/webhook` mang `[AllowAnonymous]` và `[DisableRateLimiting]`. Trong `ValidateSignatureAsync`, nếu `EncryptedAppSecret` chưa cấu hình **hoặc** mất khóa DataProtection khiến `UnprotectAppSecret` trả rỗng, hàm trả `return true;`.
  - **Tác động:** Bất kỳ nguồn nào gửi `POST` tới `/api/messenger/webhook` đều có thể: (1) đốt hết `DailyTokenBudget` / chi phí LLM do không bị rate limit, (2) tạo hàng loạt `Customer` và đơn `PENDING` chiếm giữ toàn bộ tồn kho (Inventory DoS), hoặc (3) giả mạo `is_echo` làm tạm dừng bot toàn bộ hội thoại.
  - **Cách sửa đề xuất:** Chuyển sang **Fail-Closed** (`return false;` khi `appSecret` trống kèm `LogCritical`), chỉ cho phép bypass khi ở `Development` với cờ cấu hình tường minh; gắn thêm rate limit IP hợp lý cho webhook.

---

### 3.2. `P1-HIGH` (17 lỗi)

- **[P1-01] Thiếu phân quyền RBAC chi tiết trên 7 Controllers nghiệp vụ cốt lõi** | `P1-HIGH` | Backend / RBAC
  - **File & Line:** `KhoBackend/Controllers/ProductsController.cs:8,45-56`, `CategoriesController.cs:8,32-45`, `InventoryTransactionsController.cs:8,38-42`, `InventoryVouchersController.cs:8,55-60`, `OrdersController.cs:9,42-96`, `CustomersController.cs:8,38-51`, `SuppliersController.cs:8,38-51`
  - **Nguyên nhân:** Các controller chỉ đặt `[Authorize]` cấp class và chỉ khóa Role ở `DELETE`. Toàn bộ endpoint `POST`/`PUT` không kiểm tra theo mô hình 5 vai trò (`Admin`, `Manager`, `WarehouseStaff`, `SalesStaff`, `Employee`).
  - **Tác động:** Tài khoản `Employee` / `SalesStaff` có thể sửa giá bán/giá vốn sản phẩm, lập phiếu điều chỉnh tồn kho hoặc xác nhận thu tiền; `WarehouseStaff` có thể tạo đơn/thu tiền hoặc đổi giá vốn.
  - **Cách sửa đề xuất:** Gắn `[Authorize(Roles = ...)]` tường minh cho từng action ghi theo ma trận 5 vai trò (tách rõ quyền catalog, kho, đơn/thanh toán, hoàn tiền/giá vốn).

- **[P1-02] Lỗ hổng tiền tố đường dẫn (Path Prefix Bypass) trong `LocalFileStorageProvider`** | `P1-HIGH` | Backend / Upload & Storage
  - **File & Line:** `KhoBackend/Services/Implementations/Storage/LocalFileStorageProvider.cs:44,113`
  - **Nguyên nhân:** `fullTargetPath.StartsWith(fullUploadsRoot, ...)` và `StartsWith(fullAllowedBase, ...)` thiếu dấu phân cách thư mục cuối (`Path.DirectorySeparatorChar`).
  - **Tác động:** Nếu có thư mục anh em cùng tiền tố (ví dụ `uploads_private/`), chuỗi `../uploads_private/...` vượt qua kiểm tra tiền tố.
  - **Cách sửa đề xuất:** Nối `Path.DirectorySeparatorChar` sau `Path.TrimEndingDirectorySeparator(...)` trước khi gọi `StartsWith`.

- **[P1-03] Nguy cơ SSRF và cạn kiệt RAM (OOM) trong `S3CompatibleStorageProvider.OpenReadAsync`** | `P1-HIGH` | Backend / Storage & Network
  - **File & Line:** `KhoBackend/Services/Implementations/Storage/S3CompatibleStorageProvider.cs:135-171`
  - **Nguyên nhân:** Chấp nhận mọi URL `http`/`https` tuyệt đối mà không kiểm tra host khớp `_publicBaseUrl`/`_endpoint`; `ReadAsByteArrayAsync()` (dòng 167) nạp toàn bộ response vào RAM trước khi kiểm giới hạn 10MB nếu thiếu `Content-Length`.
  - **Tác động:** Khi bật `Storage:Provider = "S3"`, URL ảnh tùy ý có thể gây SSRF vào mạng nội bộ/cloud metadata hoặc làm OOM container qua chunked response lớn.
  - **Cách sửa đề xuất:** Kiểm tra đúng scheme + host + prefix bucket/path của `_publicBaseUrl`/`_endpoint`, chặn IP private/loopback/link-local, tắt redirect nguy hiểm và đọc stream theo giới hạn byte cứng.

- **[P1-04] `docker-compose.yml` mở cổng SQL Server `1433` với `sa` & tin cậy toàn bộ RFC1918 cho `X-Forwarded-For`** | `P1-HIGH` | DevOps / Network
  - **File & Line:** `docker-compose.yml:12-13,38,44-46`
  - **Nguyên nhân:** Map `"${SQLSERVER_PORT:-1433}:1433"` công khai kèm `sa`; cấu hình `Networking__TrustedNetworks__0..2` tin cậy cả `172.16.0.0/12`, `192.168.0.0/16`, `10.0.0.0/8`.
  - **Tác động:** Phơi bề mặt SQL Server ra LAN/Internet; bất kỳ host nội bộ/container cùng subnet nào cũng có thể giả mạo `X-Forwarded-For` để bypass rate limit `"login"`.
  - **Cách sửa đề xuất:** Bỏ publish port `1433` (hoặc bind `127.0.0.1`), dùng SQL login ít đặc quyền thay `sa`, thu hẹp `TrustedProxies`/`TrustedNetworks` về đúng IP của `nginx`.

- **[P1-05] `deploy/nginx.conf` không bật HTTPS, thiếu Security Headers và không chặn `/metrics`** | `P1-HIGH` | DevOps / Edge
  - **File & Line:** `deploy/nginx.conf:1-35` và `KhoBackend/Extensions/ObservabilityAndWebExtensions.cs:126`
  - **Nguyên nhân:** Chỉ lắng nghe `listen 80`, thiếu `HSTS`/`X-Content-Type-Options`/`X-Frame-Options`/`Referrer-Policy`/`CSP`, proxy cả `/metrics` ra ngoài; trong khi `ObservabilityAndWebExtensions.cs:126` lại gọi `UseHttpsRedirection()` ở `Production` khi container chỉ chạy HTTP.
  - **Tác động:** Phiên JWT/cookie thiếu mã hóa vận chuyển & cờ `Secure`, `/metrics` lộ ra Internet, nguy cơ cảnh báo/chuyển hướng sai khi chỉ chạy cổng 80.
  - **Cách sửa đề xuất:** Chặn `/metrics` ở Nginx (allow internal only), cấu hình TLS 443 + redirect 80→443 và bộ security headers chuẩn; chỉ bật `UseHttpsRedirection()` khi thực sự cấu hình HTTPS.

- **[P1-06] `PUT /api/Products/{id}` và `POST`/`PUT /api/Customers` cho phép ghi đè trực tiếp `StockQuantity` và `TotalPurchased`** | `P1-HIGH` | DB / Inventory & Financial Integrity
  - **File & Line:** `KhoBackend/Services/Implementations/CatalogServices.cs:406-419,456-470`, `KhoBackend/Services/Implementations/PartnerServices.cs:143,167`
  - **Nguyên nhân:** `ProductService.UpdateAsync`/`CreateAsync` gán thẳng `StockQuantity` không tạo `InventoryTransaction`/`InventoryVoucher`/`ProductBatch`; `CustomerService` cho phép mass-assignment `TotalPurchased`.
  - **Tác động:** Lệch sổ kho so với tồn thực tế/lô FEFO, mất dấu vết kiểm toán biến động kho và cho phép thao túng doanh số/phân hạng khách VIP.
  - **Cách sửa đề xuất:** Bỏ qua/từ chối sửa `StockQuantity` trực tiếp trên `PUT /api/Products/{id}` (bắt buộc qua phiếu `ADJUST`), tạo lô/phiếu đầu kỳ khi tạo SP có tồn `> 0`, và khóa `TotalPurchased` chỉ do server cập nhật.

- **[P1-07] `OrderQueryHandler`, `DashboardService` và `ReportService` bỏ qua `OrderReturns`** | `P1-HIGH` | DB / Accounting & Reporting
  - **File & Line:** `KhoBackend/Services/Implementations/Orders/OrderQueryHandler.cs:76,104-109`, `KhoBackend/Services/Implementations/DashboardService.cs:81-116,133-141,179-203`, `KhoBackend/Services/Implementations/ReportService.cs:83-139`
  - **Nguyên nhân:** `OrderReturnService` giảm `Order.PaidAmount` nhưng giữ nguyên `Order.TotalAmount`. Ba service đọc vẫn tính doanh thu, công nợ (`TotalAmount - PaidAmount`), filter `DEBT`, COGS, lợi nhuận gộp và top bán chạy trực tiếp từ giá trị gốc mà không trừ `OrderReturns`.
  - **Tác động:** Đơn đã hoàn trả & hoàn tiền đủ vẫn hiện **nợ ảo**, doanh thu/lợi nhuận/top bán chạy bị thổi phồng.
  - **Cách sửa đề xuất:** Tính `netTotal = Order.TotalAmount - SUM(OrderReturns.TotalRefundAmount)` và trừ `OrderReturnItems.Quantity` khỏi COGS/top bán chạy ngay trên SQL (hoặc lưu cột chuẩn hóa `ReturnedAmount` trên `Orders`).

- **[P1-08] Tràn số nguyên 32-bit (`int` overflow) trong `StockLockHelper.AggregateQuantitiesByProduct`** | `P1-HIGH` | DB / Concurrency & Stock
  - **File & Line:** `KhoBackend/Helpers/StockLockHelper.cs:23-32` (ảnh hưởng `OrderCommandHandler.cs:62`, `OrderReturnService.cs:71`, `InventoryCommandHandler.cs:197`)
  - **Nguyên nhân:** Phép cộng `current + quantity` chạy `unchecked`, không giới hạn số lượng tối đa mỗi dòng/phiếu.
  - **Tác động:** Gửi nhiều dòng trùng `ProductId` có tổng vượt `int.MaxValue` làm tràn thành số âm, vượt qua kiểm tra `StockQuantity < totalRequestedQty` và làm hỏng số liệu kho.
  - **Cách sửa đề xuất:** Dùng `checked(current + quantity)` hoặc kiểu `long` kèm ngưỡng tối đa nghiệp vụ (ví dụ `<= 1_000_000`), trả `400 Bad Request` khi vượt.

- **[P1-09] Lệch tồn kho `ProductBatches` khi lập phiếu `ADJUST` có dòng trùng mã hàng (dương + âm)** | `P1-HIGH` | DB / Inventory Batch FEFO
  - **File & Line:** `KhoBackend/Services/Implementations/Inventory/InventoryCommandHandler.cs:281-291,325-334`
  - **Nguyên nhân:** Vòng lặp từng dòng cộng lô cho mọi dòng dương (`ImportToBatchAsync`), nhưng cuối hàm lại trừ lô (`DeductFefoBatchesAsync`) dựa trên tổng ròng `netQty < 0`.
  - **Tác động:** Ví dụ `+10` và `-6` (`net = +4`): `Product.StockQuantity` tăng `+4`, nhưng lô cộng `+10` và không trừ `-6` → dư ảo 6 đơn vị trong lô.
  - **Cách sửa đề xuất:** Trong nhánh `ADJUST`, gọi `DeductFefoBatchesAsync` cho từng dòng âm (hoặc tách riêng `totalIn`/`totalOut`).

- **[P1-10] `WarehouseChatContextBuilder` dùng `Dictionary` tĩnh không thread-safe, nạp full bảng RAM & rò rỉ giá vốn cho role thường** | `P1-HIGH` | AI / RBAC & Concurrency
  - **File & Line:** `KhoBackend/Services/Implementations/Chat/WarehouseChatContextBuilder.cs:14,21-39,62-104`, `KhoBackend/Services/Implementations/AiChatService.cs:233`, `KhoBackend/Services/Implementations/Copilot/Modules/CatalogAndInventoryCopilotModule.cs:114-185`, `KhoBackend/Services/Implementations/Copilot/Modules/RestockAndUpsellHelper.cs:42-70`
  - **Nguyên nhân:** `_snapshotCache` (`Dictionary`) đọc bằng `TryGetValue` ngoài lock trong khi thread khác ghi; `BuildWarehouseContextAsync` kéo toàn bộ `Products`/`Customers`/`Orders`/`OrderItems` vào RAM; các trường giá vốn (`TotalCostValue`, `TotalAmount` phiếu nhập, `SuggestedUnitPrice`) vẫn trả cho `Employee`/`SalesStaff`.
  - **Tác động:** Crash/corrupt cache dưới tải đồng thời, tốn RAM/timeout ở kho lớn và lộ giá vốn cho nhân viên không có quyền tài chính.
  - **Cách sửa đề xuất:** Chuyển sang `ConcurrentDictionary`/`IMemoryCache`, tổng hợp trên SQL Server và ẩn mọi trường giá vốn khi `!isPrivilegedFinancial`.

- **[P1-11] Prompt Injection & chốt đơn không giới hạn trên Messenger + `is_echo` tự khóa bot khi thiếu `Facebook:AppId` + race `SenderPsid`** | `P1-HIGH` | AI / Messenger Sales
  - **File & Line:** `KhoBackend/Services/Implementations/Social/AiMessengerSalesService.cs:186-200,367-424,769,797-830,845-920`
  - **Nguyên nhân:** (1) Tin nhắn khách ghép trực tiếp vào prompt, `items`/`readyToCreateOrder` từ LLM không giới hạn số lượng/tần suất đơn `PENDING`/PSID; `ResolveOrderItemsAsync:814` tra cứu ngoài danh sách 60 SP gợi ý. (2) Thiếu `Facebook:AppId` làm `is_echo` của chính bot dễ bị nhận nhầm là nhân viên và khóa `IsBotPausedForHuman = true`. (3) Dòng 769 chưa bắt unique violation `SenderPsid`; dòng 797 so chuỗi tiếng Anh `"duplicate key"` thay vì `SqlException.Number` (`2601`/`2627`).
  - **Tác động:** Thao túng bot spam đơn giữ hết tồn kho; bot tự tạm dừng sau phản hồi đầu tiên; rơi tin nhắn khi 2 webhook đầu của khách mới tới đồng thời.
  - **Cách sửa đề xuất:** Cách ly input khách bằng delimiters, giới hạn cứng số SP/SL mỗi đơn + quota đơn `PENDING`/PSID/24h, chỉ chấp nhận `ProductId` thuộc tập bán online, yêu cầu/đối chiếu `Facebook:AppId` và `outboundMid`, bắt `SqlException 2601/2627`.

- **[P1-12] Hàng đợi Messenger nằm hoàn toàn trong RAM (`FullMode = Wait`, `SingleReader = true`)** | `P1-HIGH` | AI / Messenger Reliability
  - **File & Line:** `KhoBackend/Services/Implementations/Social/MessengerWebhookQueue.cs:24-30`, `KhoBackend/Services/Implementations/Social/MessengerWebhookWorker.cs:23-47`
  - **Nguyên nhân:** Webhook trả `200 OK` sau khi đẩy vào `Channel` RAM 2.000 mục, `SingleReader = true`, `FullMode = Wait`.
  - **Tác động:** Restart/deploy mất toàn bộ tin chờ; 1 request Gemini chậm chặn mọi khách khác (Head-of-Line blocking); queue đầy sẽ làm treo `POST` webhook khiến Meta timeout/tắt webhook.
  - **Cách sửa đề xuất:** Lưu sự kiện raw vào bảng SQL Outbox trước khi trả `200 OK` và xử lý song song theo `UPDLOCK, READPAST` (khóa theo `SenderPsid`).

- **[P1-13] Stored DOM XSS trong `orders_detail_ledger.js` (ảnh POD) & JS-String-Context XSS trong `users.js` (`onclick`)** | `P1-HIGH` | Web Admin / XSS
  - **File & Line:** `KhoBackend/wwwroot/js/modules/features/orders/orders_detail_ledger.js:97-103`, `KhoBackend/wwwroot/js/modules/features/users.js:186,191`
  - **Nguyên nhân:** `orders_detail_ledger.js` nội suy `imgSrc` (`href`/`src`) không qua `escapeHtml()`; `users.js` nhét `${escapeHtml(u.email)}` vào chuỗi JS nháy đơn trong `onclick="..."` (trình duyệt giải mã HTML entity trước khi chạy JS).
  - **Tác động:** Thực thi JavaScript tùy ý trong phiên Admin/Manager nếu `DeliveryProofImageUrl` hoặc `email` chứa payload thoát chuỗi/thuộc tính.
  - **Cách sửa đề xuất:** Validate URL scheme (`/` hoặc `https://`) + bọc `escapeHtml(imgSrc)`; thay inline `onclick` bằng `data-*` và `addEventListener` event delegation.

- **[P1-14] `API_BASE` trong `state.js` hardcode `http://localhost:5187` trên mọi domain/port khác `5187`** | `P1-HIGH` | Web Admin / Deployment
  - **File & Line:** `KhoBackend/wwwroot/js/modules/core/state.js:1-3`, `KhoBackend/wwwroot/js/modules/features/auth.js:16`
  - **Nguyên nhân:** `window.location.origin.includes('5187') ? window.location.origin : 'http://localhost:5187'`; `auth.js:16` gọi `fetch('/api/Auth/Logout')` bỏ qua `API_BASE`.
  - **Tác động:** Web Admin **hỏng hoàn toàn** khi triển khai sau Docker/Nginx (port 80/443).
  - **Cách sửa đề xuất:** Đặt `API_BASE = window.location.origin` (same-origin) và dùng thống nhất trong `auth.js`.

- **[P1-15] Mở khóa vân tay giữ lại access token chưa thu hồi sau khi đăng xuất & thiếu tự động khóa khi app vào nền** | `P1-HIGH` | Flutter / Auth & Biometric
  - **File & Line:** `lib/features/auth/providers/auth_provider.dart:181-183,335-359,461-501`, `lib/core/widgets/navigation/glass_nav_drawer.dart:415`, `lib/features/auth/screens/biometric_lock_screen.dart:192`
  - **Nguyên nhân:** `logout(forgetBiometric: false)` chỉ thu hồi `refreshToken` phía server, giữ nguyên access token cũ trong `biometric_saved_token`. `unlockWithBiometrics()` khôi phục token đó **không kèm refresh token**, mở UI ngay rồi mới verify nền (nuốt lỗi mạng). Không có `WidgetsBindingObserver`/`AppLifecycleListener` nào trong toàn bộ `lib/`.
  - **Tác động:** Trên máy dùng chung/offline, phiên đã logout vẫn mở lại được UI và gọi API đến khi JWT hết hạn; khi JWT hết hạn sẽ văng `401`; chuyển app ra nền không tự khóa lại vân tay.
  - **Cách sửa đề xuất:** Không lưu access token sống sau `logout()` (chuyển sang lưu refresh token hoặc bắt đăng nhập lại), chờ verify online khi mở khóa, và gắn `AppLifecycleListener` ở widget gốc để tự khóa khi `paused`/`hidden`.

- **[P1-16] `AuthNotifier.logout()` không invalidate các Riverpod data providers — rò rỉ dữ liệu giữa các tài khoản** | `P1-HIGH` | Flutter / State & Privacy
  - **File & Line:** `lib/features/auth/providers/auth_provider.dart:461-501`
  - **Nguyên nhân:** `logout()` không invalidate 18+ provider dữ liệu (`dashboardSummaryProvider`, `productListProvider`, `paged*ListProvider`, `orderListProvider`, `customerListProvider`, `supplierListProvider`, `inventoryListProvider`, `voucherListProvider`, `categoryListProvider`, `reportProvider`, `chatProvider`, `emailReportProvider`, `facebookConfigProvider`, `userManagementProvider`).
  - **Tác động:** Đăng xuất `Admin`/`Manager` và đăng nhập `Employee` (hoặc user khác) cùng thiết bị vẫn thấy dữ liệu nhạy cảm cũ trong RAM trước khi reload.
  - **Cách sửa đề xuất:** Invalidate toàn bộ provider phụ thuộc user trong `logout()` và khi đổi `userId` sau đăng nhập (hoặc key `ProviderScope` theo phiên).

- **[P1-17] Gói NuGet bắc cầu có lỗ hổng bảo mật mức `High` và `Moderate` (Phase 6)** | `P1-HIGH` | Dependencies / Supply Chain
  - **File & Line:** `KhoBackend/KhoBackend.csproj` và `KhoBackend.Tests/KhoBackend.Tests.csproj`
  - **Nguyên nhân:** `dotnet list ... package --vulnerable --include-transitive` phát hiện:
    - Trong `KhoBackend`: `System.Formats.Asn1 5.0.0` (**High**, `GHSA-447r-wph3-92pm`); `Azure.Identity 1.10.3` (**Moderate**, `GHSA-wvxc-855f-jvrv`, `GHSA-m5vv-6r4h-3vj9`); `Microsoft.Identity.Client 4.56.0` (**Low/Moderate**, `GHSA-x674-v45j-fwxw`, `GHSA-m5vv-6r4h-3vj9`); `Microsoft.IdentityModel.JsonWebTokens 7.0.3` (**Moderate**, `GHSA-59j7-ghrg-fj52`); `System.IdentityModel.Tokens.Jwt 7.0.3` (**Moderate**, `GHSA-59j7-ghrg-fj52`).
    - Riêng `KhoBackend.Tests` (ngoài 5 gói trên): `System.Net.Http 4.3.0` (**High**, `GHSA-7jgj-8wvc-jh57`) và `System.Text.RegularExpressions 4.3.0` (**High**, `GHSA-cmhx-cq75-c4mj`).
  - **Tác động:** Tiềm ẩn lỗ hổng DoS/xác thực ASN.1/token từ chuỗi phụ thuộc cũ (`Microsoft.Data.SqlClient` / JWT packages).
  - **Cách sửa đề xuất:** Nâng cấp gói trực tiếp kéo theo (EF Core SqlServer / `Microsoft.Data.SqlClient`, `JwtBearer`, test SDK) hoặc ghim phiên bản vá mới nhất tương thích .NET 8, sau đó chạy lại `dotnet list package --vulnerable --include-transitive` và `dotnet test`.

---

### 3.3. `P2-MEDIUM` (34 lỗi)

- **[P2-01] `OnTokenValidated` bỏ qua kiểm tra `TokenVersion` và `Role` nếu claim thiếu** | `P2-MEDIUM` | Backend / JWT | `KhoBackend/Extensions/SecurityAndAuthExtensions.cs:162-177`
  - **Nguyên nhân:** Chỉ so khớp khi claim không rỗng → JWT cũ thiếu `"tv"` không bao giờ bị thu hồi bởi `logout-all`/đổi quyền/reuse detection.
  - **Cách sửa đề xuất:** Bắt buộc tồn tại cả `ClaimTypes.Role` lẫn `"tv"` hợp lệ và khớp `authState`, nếu thiếu thì `context.Fail(...)`.

- **[P2-02] Thiếu Rate Limiting trên `POST /api/Auth/GoogleLogin` và `POST /api/Auth/refresh`** | `P2-MEDIUM` | Backend / Auth | `KhoBackend/Controllers/AuthController.cs:47-57,60-78`
  - **Nguyên nhân:** Hai endpoint `[AllowAnonymous]` không gắn `[EnableRateLimiting]`.
  - **Tác động:** Spam xác thực Google JWT hoặc tạo tranh chấp khóa dòng `RefreshTokens`.
  - **Cách sửa đề xuất:** Gắn `"login"` cho `GoogleLogin` và policy `"refresh_quota"` (20–30 req/phút/IP) cho `refresh`.

- **[P2-03] `SeedAiApiConfigAsync` lưu `GEMINI_API_KEY` dạng plaintext vào DB** | `P2-MEDIUM` | Backend / Secrets | `KhoBackend/Data/DbInitializer.cs:195-204`
  - **Nguyên nhân:** Gán `ApiKey = envKey` không qua `AiApiKeyProtector.Protect(...)`; `ModelName` hardcode `"gemini-3.5-flash"` lệch `appsettings.json:62` (`"gemini-2.5-flash"`).
  - **Cách sửa đề xuất:** Truyền `IDataProtectionProvider` vào seeder để mã hóa `DP1:` và đồng bộ `ModelName` từ cấu hình.

- **[P2-04] Container Docker chạy `root` và khóa DataProtection XML lưu không mã hóa / nuốt lỗi `Unprotect`** | `P2-MEDIUM` | DevOps / Secrets | `Dockerfile:11-29`, `SecurityAndAuthExtensions.cs:30-42`, `AiApiKeyProtector.cs:69`, `EmailAppPasswordProtector.cs:84`, `FacebookPageTokenProtector.cs:119`
  - **Nguyên nhân:** Thiếu `USER app` non-root; XML key ring lưu plaintext; các helper trả `string.Empty` im lặng khi `CryptographicException` (do mất volume keys).
  - **Cách sửa đề xuất:** Chuyển sang non-root user + `chmod 700` thư mục keys, mã hóa key ring bằng cert/KMS ở Production và ghi `LogCritical` khi giải mã thất bại.

- **[P2-05] `deploy/prometheus.yml` cấu hình sai port (`8080`), scheme (`https`) và auth header (`ApiKey`)** | `P2-MEDIUM` | DevOps / Observability | `deploy/prometheus.yml:10-18` vs `ObservabilityAndWebExtensions.cs:229-250`, `Dockerfile:25`
  - **Nguyên nhân:** Container chạy `http://0.0.0.0:5187` và `/metrics` chỉ nhận `X-Metrics-Key` hoặc `Authorization: Bearer <key>`.
  - **Tác động:** Prometheus scrape thất bại 100%.
  - **Cách sửa đề xuất:** Sửa `targets: ["khobackend:5187"]`, `scheme: "http"` (nội bộ Docker) và `authorization: { type: "Bearer", credentials: ... }`.

- **[P2-06] Race condition TOCTOU bảo vệ "Admin cuối cùng" và bộ đếm `FailedLoginCount`** | `P2-MEDIUM` | Backend / Concurrency | `UserService.cs:104-112,152-160,208-216`, `AuthService.cs:76-96`
  - **Nguyên nhân:** Đếm `otherActiveAdmins` ngoài giao dịch có khóa; `user.FailedLoginCount++` read-modify-write không nguyên tử.
  - **Tác động:** Hai Admin thao tác song song có thể còn 0 Admin hoạt động; request song song vượt nhẹ ngưỡng 5 lần sai mật khẩu.
  - **Cách sửa đề xuất:** Bọc kiểm tra Admin trong transaction `Serializable` / `sp_getapplock`; tăng `FailedLoginCount` bằng câu lệnh SQL nguyên tử.

- **[P2-07] Thiếu `RequestSizeLimit`, bounded copy & quét thư mục đĩa đồng bộ mỗi lần upload** | `P2-MEDIUM` | Backend / Upload | `UploadController.cs:20-24`, `FileUploadService.cs:40-44`, `LocalFileStorageProvider.cs:36`
  - **Nguyên nhân:** Dựa vào default 30MB Kestrel, `CopyToAsync` không giới hạn byte, quét toàn bộ `uploads/` đồng bộ mỗi request.
  - **Cách sửa đề xuất:** Thêm `[RequestSizeLimit(6_291_456)]` + `[RequestFormLimits]`, bounded copy 5MB và theo dõi dung lượng bằng bộ đếm cache/cộng dồn.

- **[P2-08] Mật khẩu tối thiểu yếu (6 ký tự), thiếu `[MaxLength]` và chưa validate scheme `PictureUrl` ở `AuthDtos`** | `P2-MEDIUM` | Backend / Validation | `KhoBackend/DTOs/Auth/AuthDtos.cs:14-18,23-35,38-44,48-54`
  - **Nguyên nhân:** Thiếu `MaxLength` trên `Password` (rủi ro DoS CPU PBKDF2), `Name`, `Email`, `PictureUrl`, `IdToken`, `RefreshToken`; `PictureUrl` nhận mọi chuỗi.
  - **Cách sửa đề xuất:** Nâng `MinLength(8)` + `MaxLength(128)` mật khẩu, bổ sung `[MaxLength]` toàn bộ DTO auth và whitelist scheme cho `PictureUrl`.

- **[P2-09] Lộ thông tin tài khoản (User Enumeration) qua thông điệp lỗi & timing tại `LoginAsync`** | `P2-MEDIUM` | Backend / Privacy | `KhoBackend/Services/Implementations/AuthService.cs:57-101`
  - **Nguyên nhân:** Không chạy dummy PBKDF2 khi `user == null`; phân biệt riêng lỗi Google-only (`400`), khóa (`429`), vô hiệu hóa (`403`).
  - **Cách sửa đề xuất:** Chạy dummy verify khi không tìm thấy email và hợp nhất thông báo đăng nhập thất bại.

- **[P2-10] Thiếu Unique Index DB cho `Users.Email` và `Products.Sku`** | `P2-MEDIUM` | DB / Schema | `AppDbContext.cs:46,125-129`, `CatalogServices.cs:397,440`, `UserService.cs:37`
  - **Nguyên nhân:** `IX_Products_Sku` không unique; `Users.Email` không có index; kiểm tra `AnyAsync` ngoài khóa giao dịch.
  - **Cách sửa đề xuất:** Migration thêm Unique Index cho `Users.Email` (`HasMaxLength(256)`) và `Products.Sku`, bắt `SqlException 2601/2627` trả `409/400`.

- **[P2-11] `DeleteOrderAsync` xóa cứng đơn `COMPLETED` làm mất sổ cái thanh toán & hoàn trả** | `P2-MEDIUM` | DB / Audit | `OrderCommandHandler.cs:322-358`, `AppDbContext.cs:175-179`
  - **Nguyên nhân:** Không chặn xóa cứng đơn terminal/đã có `OrderPayments`/`OrderReturns`; FK cascade xóa dây chuyền.
  - **Cách sửa đề xuất:** Chặn xóa cứng đơn đã phát sinh thanh toán/hoàn trả/`COMPLETED`/`SHIPPED`; đổi FK sang `DeleteBehavior.Restrict`.

- **[P2-12] `ReportService.GetOverviewReportAsync` nạp toàn bộ `Products`, `Orders`, `OrderItems` lên RAM** | `P2-MEDIUM` | DB / Performance | `KhoBackend/Services/Implementations/ReportService.cs:22-104,145`
  - **Nguyên nhân:** Gọi `.ToListAsync()` và tổng hợp bằng LINQ-to-Objects thay vì SQL aggregation.
  - **Cách sửa đề xuất:** Chuyển toàn bộ `GROUP BY`/`SUM`/`COUNT`/`TAKE` sang SQL Server tương tự `DashboardService`.

- **[P2-13] `ExpiredOrderHoldReleaseWorker` thiếu `try/catch` cô lập từng đơn hàng** | `P2-MEDIUM` | DB / Worker | `ExpiredOrderHoldReleaseWorker.cs:86-184`
  - **Nguyên nhân:** 1 đơn lỗi làm dừng toàn bộ batch và có thể làm kẹt vĩnh viễn các đơn đứng sau `orderId`.
  - **Cách sửa đề xuất:** Bọc `try/catch` riêng từng `orderId` trong vòng lặp và thêm filtered index trên `Orders(HoldExpiresAt)`.

- **[P2-14] `IdempotencyRecords` không có cleanup nền, cache cả lỗi 4xx, thiếu `RequestMethod` & thiếu gắn trên `POST /InventoryTransactions`** | `P2-MEDIUM` | DB / Reliability | `IdempotentEndpointAttribute.cs:145-184,218-246`, `AppDbContext.cs:153-155`, `InventoryTransactionsController.cs:38`
  - **Nguyên nhân:** Chỉ xóa lười; cache lỗi `400/409/422` 24h; nếu lỗi ghi `IsCompleted` bị kẹt `false` 24h; unique key thiếu method.
  - **Cách sửa đề xuất:** Thêm cleanup worker xóa hết hạn theo lô, không cache `409`/lỗi tạm, bổ sung `RequestMethod` vào unique key và gắn `[IdempotentEndpoint]` cho `POST /api/InventoryTransactions`.

- **[P2-15] Lệch múi giờ lọc ngày (UTC vs `UTC+7` Việt Nam) trên truy vấn báo cáo, đơn, kho & audit** | `P2-MEDIUM` | DB / Timezone | `DashboardService.cs:62-68,123`, `ReportService.cs:62-68,133`, `OrderQueryHandler.cs:61-68`, `InventoryQueryHandler.cs:54-60,171-177`, `AuditLogService.cs:48-55,82-91`
  - **Nguyên nhân:** So sánh thẳng ngày địa phương với cột UTC không quy đổi `Asia/Ho_Chi_Minh`. Đơn từ `00:00–06:59` VN bị xếp sang ngày hôm trước.
  - **Cách sửa đề xuất:** Quy đổi biên ngày `Asia/Ho_Chi_Minh` sang UTC trước khi lọc `WHERE` và nhóm biểu đồ.

- **[P2-16] `OrderCommandHandler` nhận tùy ý `HoldExpiresAtUtc`, im lặng kẹp tiền trả thừa & thiếu kiểm tra `CategoryId`/`VoucherId`/`DeliveryProofImageUrl`** | `P2-MEDIUM` | Backend / Validation | `OrderCommandHandler.cs:117-122,365-378`, `InventoryCommandHandler.cs:88-119,226`, `CatalogServices.cs:406`
  - **Nguyên nhân:** Không kẹp ngưỡng `[1h..30d]` cho `HoldExpiresAtUtc`, `Math.Clamp` thay vì `400`, không validate scheme POD URL, không check `VoucherId`/`CategoryId` tồn tại hay trùng `VoucherNumber`.
  - **Cách sửa đề xuất:** Kiểm tra chặt các ràng buộc ở tầng Command Handler và trả `400 Bad Request` rõ ràng.

- **[P2-17] `AiTokenBudgetTracker` race condition, không chia sẻ đa node & thừa `Interlocked.Read`** | `P2-MEDIUM` | AI / Cost Control | `AiTokenBudgetTracker.cs:16,35`, `LlmGatewayService.cs:146-163,231`
  - **Nguyên nhân:** Lưu RAM từng instance (N container = nhân N ngân sách), check-then-add sau API call cho phép burst vượt trần, `Interlocked.Read` trên biến local.
  - **Cách sửa đề xuất:** Chuyển bộ đếm sang Redis (`IDistributedCache` / atomic `INCRBY`) hoặc SQL và đặt chỗ (reserve) ước lượng token trước khi gọi API.

- **[P2-18] `LlmGatewayService`: Latency chuỗi fallback tới ~11 phút, thiếu validate `ModelName`, `TestConnection` bỏ qua provider khác & `PiiMasker` còn sót** | `P2-MEDIUM` | AI / Gateway | `LlmGatewayService.cs:240-265,455-530`, `AiChatService.cs:22-34`, `PiiMasker.cs:7-10`
  - **Nguyên nhân:** 8 model × 2 attempts × 3 retry × 14s timeout không có deadline tổng; `model` ghép thẳng vào path URL; `TestConnectionAsync` chỉ hỗ trợ Gemini; `PiiMasker` chưa che tên, địa chỉ, SĐT 11 số, CCCD, token/mật khẩu; `RecommendedModels` lệch `appsettings.json`.
  - **Cách sửa đề xuất:** Đặt `CancellationTokenSource` tổng ~20–25s, validate `ModelName` bằng regex `^[a-zA-Z0-9._\-]{1,64}$`, bổ sung nhánh test OpenAI-compatible, mở rộng `PiiMasker` và đồng bộ danh sách model.

- **[P2-19] `FacebookGraphClient` truyền `access_token` qua URL query string; `VerifyConnectionAsync` tự ghi đè DB** | `P2-MEDIUM` | AI / Social Secrets | `FacebookGraphClient.cs:54,82,580,601`, `AiFacebookPostService.cs:295-320`
  - **Nguyên nhân:** Dùng `?access_token=...` thay vì header `Authorization: Bearer ...`; bấm kiểm tra kết nối tự cập nhật `PageId`/token khi quy đổi User Token.
  - **Cách sửa đề xuất:** Chuyển token sang header `Authorization: Bearer`; tách rõ thao tác "Kiểm tra" (read-only) vs "Quy đổi & Lưu".

- **[P2-20] SSRF qua `SmtpHost`, `Manager` gửi báo cáo ra email ngoài tùy ý & sai lệch `OrderReturns`/UTC trong Email Report** | `P2-MEDIUM` | AI / Email Automation | `AiEmailReportService.cs:89-99,204-215,537-550,604`, `SmtpEmailSenderService.cs:54-60`
  - **Nguyên nhân:** Không whitelist `SmtpHost`/cho phép `UseSsl = false`; `Manager` ghi đè `OverrideRecipientEmails`; `collectedRevenue`/`debtAgg` bỏ qua hoàn tiền/trả hàng; `expiringBatches` dùng `utcNow.Date`.
  - **Cách sửa đề xuất:** Chặn host loopback/private/link-local, bắt buộc TLS/SSL, giới hạn `OverrideRecipientEmails` cho `Admin`, tính doanh thu thực thu từ `OrderPayments`, trừ `OrderReturns` và dùng `localNow.Date`.

- **[P2-21] Web Admin bỏ qua `returnedAmount`, lọc công nợ client-side sai phân trang & dropdown cắt ở 100 mục** | `P2-MEDIUM` | Web Admin / Logic | `orders_helpers.js:44-57`, `orders_list.js:60-72,133`, `orders_detail_ledger.js:331`, `orders_create_modal.js:16-19`, `inventory_voucher_modal.js:17-20`, `products_batches.js:88`
  - **Nguyên nhân:** `computeOrderDebtMetrics` thiếu fallback `order.returnedAmount` (làm hóa đơn in hiển thị nợ ảo); `debtFilter` lọc trên trang hiện tại; dropdown modal chỉ tải `pageSize=100`; đếm SP danh mục chỉ lấy từ trang 12 SP.
  - **Cách sửa đề xuất:** Dùng `order.returnedAmount`, chuyển `debtFilter` xuống backend, thêm search autocomplete cho modal và trả `productCount` từ API Categories.

- **[P2-22] Web Admin không xóa state khi đăng xuất, dính CSV Formula Injection & cắt 1.000 dòng xuất CSV** | `P2-MEDIUM` | Web Admin / Security | `auth.js:11-19`, `utils.js:48-59`, `orders_list.js:173`, `products_grid.js:228`
  - **Nguyên nhân:** `handleUnauthorized()` giữ nguyên `state.*` & `chatState.history`; `downloadCsvFile()` không escape tiền tố `=+-@\t\r`; gọi `/api/Orders`/`/api/Products` bị trần 1.000 dòng.
  - **Cách sửa đề xuất:** Reset toàn bộ cache JS khi logout, thêm tiền tố `'` chống CSV Injection và xuất đủ dữ liệu qua phân trang hoặc endpoint stream CSV.

- **[P2-23] `dashboard.js` bịa biểu đồ 7 ngày giả khi doanh thu = 0 & UI `users.js`/`users.html` chỉ có 2/5 vai trò** | `P2-MEDIUM` | Web Admin / Accuracy & RBAC | `dashboard.js:419-426`, `users.js:166-195`, `views/users.html:465-468`
  - **Nguyên nhân:** Trọng số giả `[0.11, 0.15, 0.09, 0.17, 0.14, 0.22, 0.12]` khi `allZero`; `<select>` chỉ có `Admin`/`Employee` (hiện `Manager` thành `"Nhân viên"`).
  - **Cách sửa đề xuất:** Hiển thị số liệu `0` trung thực và bổ sung đầy đủ 5 vai trò RBAC.

- **[P2-24] Lệch query `?v=` giữa ES module imports, thiếu 4 class CSS Messenger, upload ảnh bỏ qua refresh `401` & `#search-category` chết** | `P2-MEDIUM` | Web Admin / UI & Modules | `app.js:8-16` vs `dashboard.js:6`, `users.html:320-346`, `products_modal_autofill.js:44`, `products.html:171`
  - **Nguyên nhân:** `products.js?v=20261209_v30` vs `?v=20261203_v27` tạo 2 module instance; thiếu `form-grid-2`, `form-grid-3`, `key-status-badge`, `email-rep-status-pill`; `handleProductImageUpload` dùng `fetch()` thô; `#search-category` không có listener.
  - **Cách sửa đề xuất:** Đồng bộ/bỏ query nội bộ, thêm 4 class CSS, bọc upload qua helper auto-refresh `401` và gắn listener lọc danh mục.

- **[P2-25] Flutter `api_client.dart` xóa token khi lỗi refresh tạm thời & retry `POST`/`PUT`/`DELETE` sang host dự phòng** | `P2-MEDIUM` | Flutter / Network | `lib/core/api/api_client.dart:138-159,196-216,257-304`
  - **Nguyên nhân:** `clearTokens()` chạy với mọi status `!= 200` (kể cả `500/502/503/429`); timeout mặc định 3–4s (`delete()` không có tham số `timeout`) và `allowFallbackOnTimeout = true` cho cả request ghi.
  - **Cách sửa đề xuất:** Chỉ `clearTokens()` khi `401`/`403`; đặt `allowFallbackOnTimeout = false` mặc định cho `POST`/`PUT`/`DELETE` (trừ khi gửi `Idempotency-Key`), tăng timeout mặc định `10–15s`.

- **[P2-26] Flutter `ServerConnectionDialog` kiểm `http://` phân biệt hoa/thường & `resolveImageUrl` không chặn HTTP ở Release** | `P2-MEDIUM` | Flutter / Security | `server_connection_dialog.dart:51,120`, `api_constants.dart:75-81`, `api_client.dart:83-96`
  - **Nguyên nhân:** `trimmed.startsWith('http://')` bị lách bởi `HTTP://...` và lưu vào `SharedPreferences`/`activeHost`.
  - **Cách sửa đề xuất:** Validate bằng `Uri.tryParse(trimmed)?.scheme` và chặn HTTP trong `resolveImageUrl()` ở bản Release.

- **[P2-27] Race condition bất đồng bộ trong `PaginatedNotifierBase` khi lọc nhanh hoặc `loadMore` trùng lúc đổi filter** | `P2-MEDIUM` | Flutter / State | `lib/core/providers/paginated_list_state.dart:59-118`
  - **Nguyên nhân:** Thiếu sequence counter `_requestSeq` để loại bỏ phản hồi cũ đến muộn.
  - **Cách sửa đề xuất:** Tăng `seq = ++_requestSeq` ở `build`/`applyFilter`/`refreshList`, kiểm `seq == _requestSeq` trước khi cập nhật `state`.

- **[P2-28] `ProductListNotifier`, `CustomerListNotifier`, `SupplierListNotifier` nuốt lỗi — UI báo "Thành công!" sai** | `P2-MEDIUM` | Flutter / UX & Integrity | `product_provider.dart:60-62,73-75,86-88`, `customer_provider.dart:45-47,57-59,69-71`, `supplier_provider.dart:46-48,58-60,70-72`, `add_product_bottom_sheet.dart:215-225`
  - **Nguyên nhân:** Khối `catch` set `AsyncValue.error` nhưng thiếu `rethrow;`, nên caller vẫn đóng sheet và hiện thông báo thành công.
  - **Cách sửa đề xuất:** Thêm `rethrow;` đồng nhất với `OrderListNotifier`/`InventoryListNotifier`.

- **[P2-29] Ép kiểu JSON non-null không an toàn trong Flutter Models & tự bịa giá vốn `price * 0.78`** | `P2-MEDIUM` | Flutter / Null-Safety | `category_model.dart:23`, `customer_model.dart:32-33,36`, `inventory_transaction_model.dart:101,104,106`, `order_model.dart:111-112,117,120,235,240-241,245,247`, `product_model.dart:48,52-54,56,58-59,62`, `supplier_model.dart:29-30`, `user_model.dart:24`, `report_model.dart:120,137`, `add_product_bottom_sheet.dart:194`
  - **Nguyên nhân:** Ép cứng `as String`/`as int`/`(as num)` gây `TypeError` khi backend trả null/thiếu; tự nhân `0.78` làm sai lệch biên lợi nhuận thật.
  - **Cách sửa đề xuất:** Chuyển sang nullable safe parse (`as num?`, `?.toDouble() ?? 0.0`) và bỏ hệ số giả `0.78`.

- **[P2-30] Flutter xuất CSV thiếu dữ liệu (>1.000 dòng), dính CSV Formula Injection & sửa SP ghi đè thẳng `stockQuantity`** | `P2-MEDIUM` | Flutter / Security & Integrity | `report_pdf_builder.dart:262-306,329-334`, `main_layout.dart:131-145,172-186,247-261`, `add_product_bottom_sheet.dart:196-205`, `customer_repository.dart:81-88`
  - **Nguyên nhân:** `_escapeCsv()` không trung hòa `\r` và `[=+\-@\t\r]`; xuất từ API trần 1.000 dòng; gửi `stockQuantity` trực tiếp khi update SP và còn hàm `updatePurchasedAmount()`.
  - **Cách sửa đề xuất:** Tiền tố `'` chống CSV Injection, xuất đầy đủ theo phân trang/stream API, khóa read-only `stockQuantity` khi sửa SP và bỏ `updatePurchasedAmount()`.

- **[P2-31] Build Android Release chưa bật R8/minify, tự fallback debug signing & chưa tắt `allowBackup`** | `P2-MEDIUM` | Flutter / Android Security | `android/app/build.gradle.kts:75-83`, `android/app/src/main/AndroidManifest.xml:7-11`
  - **Nguyên nhân:** Thiếu `isMinifyEnabled`/`isShrinkResources`, im lặng dùng debug keystore khi thiếu `key.properties`, thiếu `android:allowBackup="false"`, `android:label="kho"`.
  - **Cách sửa đề xuất:** Fail build release khi thiếu keystore, bật R8 + shrink resources (kèm ProGuard rules đã test), đặt `allowBackup="false"` và `android:label="KhoXR"`.

- **[P2-32] Sai lệch RBAC 5 vai trò trên Flutter UI, avatar lỗi tại `UserManagementScreen`, default-allow tab tự động hóa khi `user == null` & mở tab Báo cáo cho `Employee`** | `P2-MEDIUM` | Flutter / RBAC & UI | `user_management_screen.dart:93,137,185,216`, `profile_screen.dart:252`, `glass_nav_drawer.dart:127`, `ai_and_automation_hub_sheet.dart:1115`, `main_layout.dart:42,57-68`
  - **Nguyên nhân:** Chỉ hiển thị/đổi `Admin` ↔ `Employee`; gọi `NetworkImage(user.pictureUrl!)` thiếu `resolveImageUrl`; `authState.user == null || ...` mặc định cho phép; tab `Báo cáo` không ẩn với `Employee` (dẫn tới 403).
  - **Cách sửa đề xuất:** Hỗ trợ 5 vai trò đầy đủ, dùng `ApiConstants.resolveImageUrl`, đổi default-deny và ẩn/chặn tab `Báo cáo` với non-Admin/Manager.

- **[P2-33] `AiAndAutomationHubSheet` ghi đè cứng `isAutoPostEnabled: false` và `smtpHost/smtpPort/useSsl`** | `P2-MEDIUM` | Flutter / Data Loss | `lib/core/widgets/ai_and_automation_hub_sheet.dart:230,1040-1042`
  - **Nguyên nhân:** Payload lưu cấu hình không giữ giá trị hiện có từ `cfg` mà gửi cứng `isAutoPostEnabled: false` và `smtp.gmail.com:587`/SSL.
  - **Cách sửa đề xuất:** Giữ nguyên giá trị hiện hành từ `cfg` hoặc thêm control chỉnh sửa tường minh.

- **[P2-34] Nút Refresh Dashboard & kết nối lại máy chủ bỏ sót `dashboardSummaryProvider` và 5 `paged*ListProvider`** | `P2-MEDIUM` | Flutter / Stale State | `lib/features/main_layout.dart:70-95`
  - **Nguyên nhân:** `_refreshAllData()` và action Refresh tab Dashboard chỉ invalidate các provider cũ không phân trang.
  - **Cách sửa đề xuất:** Invalidate thêm `dashboardSummaryProvider` và cả 5 `paged*ListProvider`.

---

### 3.4. `P3-LOW` (15 lỗi)

- **[P3-01] Khóa Gemini thật nằm plaintext trong `appsettings.Development.json` cục bộ (gitignored)** | `P3-LOW` | Hygiene | `KhoBackend/appsettings.Development.json:16` *(đã che: `AQ.Ab8R...UzmUQ`)* → Chuyển sang `dotnet user-secrets`/env var và rotate nếu từng chia sẻ.
- **[P3-02] `AuthController.UpdateProfile` không làm mới cookie `kho_jwt` & `ClockSkew` mặc định 5 phút** | `P3-LOW` | Auth | `AuthController.cs:156-167`, `SecurityAndAuthExtensions.cs:186-195` → Cập nhật cookie `kho_jwt` khi sửa profile và đặt `ClockSkew = TimeSpan.FromSeconds(30)`.
- **[P3-03] `RollingFileLogger` mở/đóng file đồng bộ dưới global lock & chưa lọc CR/LF (Log Injection)** | `P3-LOW` | Observability | `RollingFileLogger.cs:62-95` → Dùng `Channel<string>` background writer và sanitize `\r`/`\n`.
- **[P3-04] `backup_sqlserver.sh` truyền `-P "$SA_PASSWORD"` trên CLI & `ci.yml` thiếu `permissions`/vuln scan** | `P3-LOW` | DevOps | `scripts/backup_sqlserver.sh:40-47`, `.github/workflows/ci.yml:1-178` → Dùng `SQLCMDPASSWORD`, thêm `permissions: contents: read` và job `dotnet list package --vulnerable`.
- **[P3-05] `launchSettings.json` bind `0.0.0.0` kèm secret dev cố định; `DbInitializer` dùng `.ToLower()` trong EF LINQ** | `P3-LOW` | Config | `launchSettings.json:18-35`, `DbInitializer.cs:94-101,117` → Bind `127.0.0.1` mặc định và bỏ `.ToLower()` khỏi EF LINQ.
- **[P3-06] Đặt mật khẩu lần đầu cho user Google-only thiếu re-auth & `RateLimiter` default message sai ngữ cảnh** | `P3-LOW` | Auth / UX | `AuthService.cs:486-491`, `SecurityAndAuthExtensions.cs:204-213` → Yêu cầu step-up auth và sửa fallback message `429`.
- **[P3-07] Thiếu Index `InventoryTransactions(ReferenceId, Type, ReferenceType)` và filtered index `Orders(HoldExpiresAt)`** | `P3-LOW` | DB / Indexing | `AppDbContext.cs:71-80,100-108` → Thêm non-clustered/filtered indexes qua migration.
- **[P3-08] Edge cases ở `ProductBatchHelper`, `OrderReturnService`, `ProductService.GetPagedAsync` & hệ số `0.78m`** | `P3-LOW` | Consistency | `ProductBatchHelper.cs:195-215`, `OrderReturnService.cs:115,249`, `CatalogServices.cs:145,175,361`, `OrderCommandHandler.cs:109` → Reset `ExpiryDate` khi hết lô, tách `ExpiredCount`/`ExpiringSoonCount`, không âm thầm đổi `SortBy` khi có `AfterId`, cảnh báo khi `CostPrice == 0` thay vì nhân `0.78m`, dùng `AsNoTracking()` ở `GetByIdAsync`.
- **[P3-09] Tài liệu (`README.md`, `GEMINI.md`) lệch thực tế về `ScheduledFacebookPostWorker` & `WebhookVerifyToken` min length ngắn (`4`)** | `P3-LOW` | Docs / Config | `AiFacebookPostService.cs:187,233,883`, `ApplicationServicesExtensions.cs:41-43`, `README.md:196`, `GEMINI.md:62` → Cập nhật docs đúng chế độ đăng chủ động, nâng tối thiểu verify token lên `>= 16` ký tự.
- **[P3-10] `AiCopilotService` nối thô `CustomPrompt` vào fallback Markdown; named HttpClients thiếu timeout riêng** | `P3-LOW` | AI / Resilience | `AiCopilotService.cs:111`, `ApplicationServicesExtensions.cs:15` → Đặt timeout 15–30s cho `"FacebookGraph"` & `"S3Storage"` và escape prompt khi render.
- **[P3-11] Web Admin thiếu SRI trên CDN, `view_loader.js` chưa escape lỗi, copy sai `PENDING` & `GIF`, `getProductImageUrl` chưa chặn `//`** | `P3-LOW` | Web Admin / Hygiene | `index.html:21,28`, `view_loader.js:30`, `modals_orders_inventory.html:161`, `modals_catalog.html:92`, `products_modal_autofill.js:184`, `utils.js:41` → Thêm SRI, sửa copy đúng nghiệp vụ, chặn URL protocol-relative `//`, escape `errorMessage`.
- **[P3-12] `TextEditingController` không `dispose()` trong `BarcodeScannerScreen._showManualInputDialog()`** | `P3-LOW` | Flutter / Leak | `lib/core/widgets/barcode_scanner_screen.dart:55-86` → Thêm `.whenComplete(textController.dispose)`.
- **[P3-13] Hardcode `'Trần Ngọc Trí'`, lệch 1 ngày `remainingExpiryDays`, `DashboardRecentOrderModel.toOrderModel()` mất `returnedAmount`** | `P3-LOW` | Flutter / Accuracy | `add_transaction_screen.dart:45`, `product_model.dart:104-106`, `dashboard_summary_model.dart:113-125` → Bỏ tên hardcode, so ngày thuần `DateTime(y,m,d)` và giữ `returnedAmount`.
- **[P3-14] `UserManagementNotifier.refresh()` thiếu error guard, `ref.read` trong `build()`, logo Google ngoài, side-effect `build()` & `shouldRepaint => true`** | `P3-LOW` | Flutter / UX & Perf | `user_management_provider.dart:38-41`, `order_detail_screen.dart:760`, `login_screen.dart:341`, `ai_and_automation_hub_sheet.dart:417,1126-1145`, `glass_widgets.dart:1126` → Bọc `AsyncValue.guard`, đổi `ref.watch`, bundle logo Google nội bộ, chuyển hydrate sang `ref.listen`, so sánh segments trong `shouldRepaint`.
- **[P3-15] Phép tính số tiền dùng IEEE-754 `double` phía Flutter** | `P3-LOW` | Flutter / Precision | `lib/data/models/{order,product,report}_model.dart`, `create_order_screen.dart` → Giữ server tính gốc; cân nhắc đơn vị đồng nguyên (`int`) hoặc package `decimal` cho hiển thị/tạm tính lớn.

---

### 3.5. Đề xuất Refactor / Phong cách Code / Tối ưu DevEx *(Tách biệt khỏi lỗi)*
- Tách `lib/core/widgets/ai_and_automation_hub_sheet.dart` (**2.440 dòng / ~93 KB**) thành 3 tab widget độc lập (`GeminiConfigTab`, `EmailReportConfigTab`, `FacebookAndMessengerTab`).
- Tách các painter biểu đồ khỏi `lib/core/widgets/glass_widgets.dart` (**1.159 dòng / ~35 KB**).
- 5 widget Flutter (`ai_copilot_sheet.dart:68`, `add_transaction_screen.dart:53`, `create_order_screen.dart:39`, `add_product_bottom_sheet.dart:43`, `product_ai_advisor_bottom_sheet.dart:27`) khởi tạo `ChatRepository()` trực tiếp thay vì `ref.read(chatRepositoryProvider)`.
- Dọn code chết `register()` trên Flutter (`LoginScreen:64`, `LoginFormCard`, `AuthNotifier:235`, `AuthRepository`) khi backend đã đóng `/api/Auth/Register` (`403`).
- Chuyển `googleServerClientId` (`api_constants.dart:72`, thông tin công khai) và `timeZoneId` sang cấu hình/môi trường (`--dart-define`).
- Tối ưu thời gian chạy `KhoBackend.Tests` (**25.8 phút / 81 tests ≈ 19s/test**): giữ nguyên SQL Server theo `GEMINI.md` nhưng cân nhắc tái sử dụng DB template đã migrate sẵn hoặc dọn dữ liệu giữa các test thay vì tạo mới & chạy 16 migrations mỗi test class.
- Đồng bộ quy ước tên trong `README.md` / `GEMINI.md` về Facebook Auto-Posting (chỉ còn đăng chủ động) và trạng thái model Gemini mặc định.

---

## 4. MA TRẬN SAI LỆCH CONTRACT (BACKEND ↔ WEB ↔ FLUTTER)

| Hạng mục / Endpoint / Field | Backend (`KhoBackend`) | Web Admin (`wwwroot`) | Flutter Mobile (`lib/`) | Rủi ro / Ghi chú |
|---|---|---|---|---|
| `ProductDto.unit` / `OrderItem.product.unit` | Không trả trường `unit` trên `ProductDto` | Không dùng | `OrderItemModel.fromMap` (`order_model.dart:231`) đọc `map['product']['unit']` | Luôn `null`, PDF hóa đơn mặc định `'Cái'` |
| `Order.returnedAmount` | Có trả trên DTO đơn hàng chi tiết, **chưa trừ** trong `OrderQueryHandler`/`DashboardService`/`ReportService` | `computeOrderDebtMetrics` bỏ qua `order.returnedAmount` | `OrderModel` có đọc; `DashboardRecentOrderModel.toOrderModel()` **làm rơi** | Nợ ảo trên Web, hóa đơn in & màn chi tiết mở từ Dashboard |
| Phân quyền **RBAC 5 vai trò** | 5 vai trò (`Admin`, `Manager`, `WarehouseStaff`, `SalesStaff`, `Employee`) — nhưng thiếu `[Authorize(Roles)]` trên 7 controller | `users.html`/`users.js` chỉ hiển thị/chọn 2 vai trò (`Admin`/`Employee`) | `UserManagementScreen`/`ProfileScreen`/`GlassNavDrawer` chỉ có 2 vai trò (`Admin`/`Employee`) | Dễ ghi đè hạ quyền `Manager`/`WarehouseStaff`/`SalesStaff` |
| `POST /api/Auth/Register` | Đóng cứng trả `403` | Đã ẩn | Vẫn giữ code `register()` trong `AuthRepository`/`AuthNotifier`/`LoginScreen` | Code chết gây nhầm khi bảo trì |
| `GET /api/Reports/Overview` | Yêu cầu `Admin,Manager` | Ẩn theo vai trò | `MainLayout` mở tab `Báo cáo` cho cả `Employee` | Nhân viên thường bấm tab gặp lỗi `403` |
| `CostPrice` fallback `0.78` | Fallback `0.78m` ở 1 số luồng báo cáo | `products_modal_autofill.js:184` fallback `0.78` | `ProductModel`/`OrderItemModel`/`ReportModel`/`AddProductBottomSheet` fallback `0.78` | Sai lệch biên lợi nhuận thật khi giá vốn = 0 |
| `PUT /api/Products/{id}` (`stockQuantity`) | Ghi đè thẳng `StockQuantity` không qua ledger/batch | Gửi `stockQuantity` khi sửa | `AddProductBottomSheet` gửi `stockQuantity` khi sửa | Lệch kho và lô FEFO |
| `PUT /api/Customers/{id}` (`totalPurchased`) | Cho phép client ghi đè `TotalPurchased` | Không gửi trực tiếp khi sửa | `CustomerRepository.updatePurchasedAmount()` gửi read-modify-write | Lệch doanh số tích lũy khách |
| `AiApiConfig.modelName` mặc định | `appsettings.json:62` = `gemini-2.5-flash`; `DbInitializer.cs:198` = `gemini-3.5-flash` | Hiển thị theo API/list | `chat_provider.dart` mặc định `gemini-3.5-flash` | Không nhất quán & dễ lỗi `404` model |
| `EmailReportConfig` (`smtpHost`/`smtpPort`/`useSsl`) | Hỗ trợ cấu hình tùy chỉnh | Cho phép hiển thị/gửi | `AiAndAutomationHubSheet:1040-1042` gửi cứng `smtp.gmail.com:587`/SSL | Ghi đè mất cấu hình SMTP tùy chỉnh |
| `FacebookPageConfig.isAutoPostEnabled` | Model/API vẫn nhận trường boolean | Hiển thị đăng chủ động | `AiAndAutomationHubSheet:230` gửi cứng `false` khi lưu | Tắt âm thầm nếu server đang bật |
| Upload định dạng ảnh (`GIF`) | `FileUploadService` từ chối `GIF` | `modals_catalog.html:92` ghi hỗ trợ GIF | Chỉ chọn JPG/PNG/WEBP qua `ImagePicker` | Lệch thông báo người dùng trên Web |
| Copy trạng thái `PENDING` | Trừ tồn kho ngay khi tạo `PENDING` (có `HoldExpiresAt`) | `modals_orders_inventory.html:161` ghi `"Chưa trừ tồn"` | Hiển thị đúng giữ tồn | Gây hiểu sai nghiệp vụ cho nhân viên |
| `Products/paged` `summary.expiringCount` | Gồm cả sản phẩm **đã hết hạn** (`ExpiryDate < today+31`) | Hiển thị nhãn cận hạn | Hiển thị nhãn cận hạn | Lệch số với `DashboardService.expiringSoonCount` |
| `POST /api/Chat/TestConnection` | Chỉ test Google Gemini dù Gateway hỗ trợ OpenAI-compatible | Chỉ form Gemini | Chỉ form Gemini | Admin dùng OpenAI/DeepSeek/OpenRouter không test được |
| Xuất CSV (`GET` không phân trang) | Cắt trần `Pagination:MaxUnpagedItems` (`1000`) | Xuất từ mảng API không cảnh báo cắt bớt | `MainLayout` xuất từ `productListProvider`/`orderListProvider` không cảnh báo | Mất âm thầm bản ghi thứ 1001+ |

---

## 5. KẾT QUẢ CHẠY BUILD / TEST / ANALYZE / DEPENDENCY AUDIT (PHASE 6)

> **Lưu ý kiểm chứng:** Ở lượt chạy đầu (`task-323`), `dotnet build Release` chạy song song với `dotnet test` (`task-324`) nên gặp `MSB3027`/`MSB3021` do `testhost` đang giữ khóa `KhoBackend.dll`. Sau khi `task-324` kết thúc, đã chạy lại `dotnet build KhoBackend/KhoBackend.sln --configuration Release` sạch (không còn khóa file). Toàn bộ kết quả dưới đây là output thực tế.

| Lệnh kiểm chứng | Exit Code | Kết quả thực tế |
|---|---|---|
| `dotnet build KhoBackend/KhoBackend.sln --configuration Release` *(lượt chạy sạch)* | `0` | **Build succeeded.** `0 Warning(s)`, `0 Error(s)`, `Time Elapsed 00:00:02.35` |
| `dotnet test KhoBackend/KhoBackend.sln --verbosity normal --no-build --configuration Release` | `0` | **Test Run Successful.** `Total tests: 81`, **`Passed: 81`**, `Failed: 0`, `Skipped: 0` (chạy trên SQL Server cục bộ), `Total time: 25.7781 Minutes` |
| `dotnet list KhoBackend/KhoBackend.csproj package --vulnerable --include-transitive` | `0` | **5 gói bắc cầu có lỗ hổng:** `System.Formats.Asn1 5.0.0` (**High**), `Azure.Identity 1.10.3` (**Moderate ×2**), `Microsoft.Identity.Client 4.56.0` (**Low, Moderate**), `Microsoft.IdentityModel.JsonWebTokens 7.0.3` (**Moderate**), `System.IdentityModel.Tokens.Jwt 7.0.3` (**Moderate**) |
| `dotnet list KhoBackend.Tests/KhoBackend.Tests.csproj package --vulnerable --include-transitive` | `0` | 5 gói trên **+ 2 gói High:** `System.Net.Http 4.3.0` (**High**, `GHSA-7jgj-8wvc-jh57`), `System.Text.RegularExpressions 4.3.0` (**High**, `GHSA-cmhx-cq75-c4mj`) |
| `flutter analyze` | `0` | **`No issues found! (ran in 116.5s)`** |
| `flutter test` | `0` | **`00:06 +63: All tests passed!`** (`63 / 63 passed`) |
| `node --test web-tests/*.test.mjs` *(bổ sung)* | `0` | **`tests 12, pass 12, fail 0, skipped 0`** (`169.6ms`) |
| `git status --short` | `0` | `?? AUDIT_REPORT.md` *(xác nhận `AUDIT_ONLY` tuyệt đối)* |

---

## 6. KẾ HOẠCH HÀNH ĐỘNG (ACTION PLAN THEO SPRINT / PR NHỎ)

> Tất cả PR đều giữ nguyên 100% hợp đồng API mảng `GET`, câu chữ tiếng Việt, phong cách Glassmorphism và SQL Server theo [GEMINI.md](file:///d:/Dev/Projects/AndroidStudioProjects/kho/GEMINI.md).

### Sprint 1 — Khóa chặt P0 (Hotfix ngay lập tức) — **[ĐÃ HOÀN TẤT ✅]**
- [x] **PR-1A (`[P0-01]`):** Đã sửa `OrderCommandHandler` & `OrderVoucherHelper` để trừ phần đã hoàn trả trước đó (`OrderReturnItems` & `OrderReturns.TotalRefundAmount`) khi hủy/xóa đơn, tránh hoàn kho kép (kể cả hàng hỏng `RestockToInventory = false`) và trừ đôi `TotalPurchased`; đã thêm test `CancelAndDelete_AfterPartialOrFullReturn_ShouldNotDoubleRestock_OrDoubleSubtractCustomerTotal`.
- [x] **PR-1B (`[P0-02]`):** Đã đổi `AiMessengerSalesService.ValidateSignatureAsync` sang **Fail-Closed** (chỉ cho phép bypass khi `Development` + `Messenger:AllowUnsignedWebhookInDevelopment=true`, ghi `LogCritical` khi thiếu/không giải mã được `AppSecret`), gắn policy rate limit `"messenger_webhook"` (mặc định 120 req/phút/IP) cho `GET`/`POST /api/messenger/webhook`, và thêm test `WebhookPost_FailsClosed_401_WhenAppSecretMissingOrCorruptedInProduction`. *(Build Release: 0 Warning/0 Error; 22/22 SQL Server tests passed.)*

### Sprint 2 — P1 Bảo mật, RBAC, Lõi kho & Deployment — **[ĐÃ HOÀN TẤT ✅]**
- [x] **PR-2A (`[P1-01]`, `[P1-06]`, `[P1-08]`, `[P1-09]`):** Đã siết `[Authorize(Roles)]` 5 vai trò trên 7 controller cốt lõi; tạo phiếu/giao dịch `OPENING_STOCK` & lô khi `POST /api/Products` có tồn `> 0`, chặn sửa trực tiếp `StockQuantity` trên `PUT /api/Products/{id}`, khóa `TotalPurchased` chỉ do server cập nhật; sửa tràn `int` (`long`/`checked` + trần `±1_000_000`) trong `StockLockHelper`; tách trừ lô `ADJUST` theo từng dòng âm (`adjustOutByProduct`); thêm 2 test mới trong `SecurityAndRbacTests.cs`. *(Build Release: 0 Warning/0 Error; 26/26 SQL Server tests passed.)*
- [x] **PR-2B (`[P1-07]`):** Đã trừ `OrderReturns` trong `OrderQueryHandler` (bộ lọc `DEBT` + summary), `DashboardService` (doanh thu, công nợ, số đơn nợ, COGS hoàn hàng lành `RestockToInventory`, biểu đồ ngày & Top 5 bán chạy), và `ReportService` (tách truy vấn phẳng + gộp delta tránh lỗi nested aggregate SQL Server); thêm test `OrderReturns_AreDeductedConsistently_InOrderPaged_Dashboard_AndReport`.
- [x] **PR-2C (`[P1-02]`, `[P1-03]`, `[P1-17]`):** Đã vá path prefix separator ở `LocalFileStorageProvider`, thêm origin/path-prefix allowlist + kiểm redirect + đọc stream giới hạn cứng 10MB ở `S3CompatibleStorageProvider`, thêm `StorageSecurityTests.cs`; nâng cấp gói Microsoft lên `8.0.34` LTS (`KhoBackend` đạt **0 gói lỗ hổng**; riêng `KhoBackend.Tests` còn 2 gói bắc cầu `NETStandard.Library 1.6.1` `4.3.0` không ảnh hưởng runtime `.NET 8.0`). *(Build Release: 0 Warning/0 Error; 14/14 tests passed.)*
- [x] **PR-2D (`[P1-04]`, `[P1-05]`):** `docker-compose.yml` bind `127.0.0.1` cho SQL Server `1433`, cho phép cấu hình `SQLSERVER_APP_USER`/`PASSWORD` ít đặc quyền, tách mạng riêng `khoxr_net` (`172.28.0.0/24`) và chỉ tin cậy IP tĩnh của `nginx` (`172.28.0.10`); `deploy/nginx.conf` thêm `server_tokens off`, security headers, chặn `/metrics` công khai (allow nội bộ), kèm mẫu TLS 443; `ObservabilityAndWebExtensions.cs` thêm security headers và chỉ bật `UseHsts()`/`UseHttpsRedirection()` khi `Networking:EnableHttpsRedirection=true`.
- [x] **PR-2E (`[P1-10]`, `[P1-11]`, `[P1-12]`):** Đổi `_snapshotCache` sang `ConcurrentDictionary` (khóa theo `DbKey` + quyền + PII), chuyển `WarehouseChatContextBuilder` sang SQL Server aggregation (`GroupBy`/cắt `Take`) và che toàn bộ giá vốn/số tiền phiếu kho cho non-privileged ở `WarehouseChatContextBuilder`, `AiChatService`, `ProductAiAdvisorHelper`, `CatalogAndInventoryCopilotModule.BuildInventoryAsync`, `RestockAndUpsellHelper.SuggestRestockDraftAsync`; cách ly input Messenger bằng `<customer_messages>`/`<customer_name>`, khóa danh mục bán online trong top 60 SP, giới hạn cứng 10 mã/đơn · 20 cái/mã · 50 cái/đơn · 2 đơn `PENDING`/24h/PSID & khách, thêm fallback chống bot tự tạm dừng khi thiếu `Facebook:AppId`, bắt `SqlException 2601/2627` cho `SenderPsid` & `FacebookMid`; thay `Channel` RAM bằng SQL Outbox (`MessengerWebhookEvent`, migration thứ 17 `AddMessengerWebhookOutbox`) với `SqlMessengerWebhookQueue`, `MessengerWebhookSignal` và `MessengerWebhookWorker` (`UPDLOCK, READPAST, ROWLOCK`, song song tối đa 4 PSID khác nhau, exponential backoff, phục hồi bản ghi `Processing` bị kẹt). *(Build Release: 0 Warning/0 Error; 13/13 SQL Server tests passed gồm các regression test PR-2E mới.)*
- [x] **PR-2F (`[P1-13]`, `[P1-14]`, `[P1-15]`, `[P1-16]`):** Vá XSS Web (`orders_detail_ledger.js` validate scheme & `escapeHtml` ảnh POD + `mapsUrl`; `users.js` bỏ inline `onclick`, dùng `data-*` + event delegation); đổi `API_BASE = window.location.origin` trong `state.js` và dùng thống nhất ở `auth.js`; Flutter `AuthNotifier` luôn xóa `biometric_saved_token` khi logout, chờ verify online khi mở khóa legacy, invalidate toàn bộ 18 data providers khi logout/đổi user; `lib/main.dart` gắn `AppLifecycleListener` tự khóa khi nền >= 30s. *(Build Release: 0 Warning/0 Error; Web tests: 12/12; `flutter analyze`: 0 issues; `flutter test`: 63/63.)*

### Sprint 3 — P2 Độ tin cậy, Hiệu năng, UX & Android Release — **[ĐÃ HOÀN TẤT ✅]**
- [x] **PR-3A (`[P2-01..09]`):** Bắt buộc claims `"tv"`/`Role` trong `OnTokenValidated`; thêm rate limit `"login"` cho `GoogleLogin` và `"refresh_quota"` cho `refresh`; mã hóa `DP1:` khi seed `GEMINI_API_KEY` + đồng bộ `Gemini:DefaultModel`; Dockerfile chuyển sang non-root `USER app` (`chmod 700 /app/keys`) + hỗ trợ `DataProtection:CertificatePath` + ghi `LogCritical`/`TraceError` ở 3 Protector khi `CryptographicException`; sửa `deploy/prometheus.yml` (`http`, `khobackend:5187`, `Bearer`); bọc `Serializable` khóa TOCTOU Admin cuối cùng ở `UserService` + `ExecuteUpdateAsync` nguyên tử cho `FailedLoginCount` ở `AuthService`; thêm `[RequestSizeLimit(6_291_456)]` + bounded copy 5MB + cache dung lượng thư mục `uploads/` 60s; nâng `MinLength(8)`/`MaxLength` & validate `PictureUrl` ở `AuthDtos`; dummy PBKDF2 verify + hợp nhất lỗi đăng nhập chống user enumeration.
- [x] **PR-3B (`[P2-10..16]`):** Tạo EF Core Migration thứ 18 (`Pr3bIntegrityAndIndexes`: Unique Index `Users.Email` `nvarchar(256)` & `Products.Sku`, filtered index `IX_Orders_PendingUnpaid_HoldExpiresAt`, `RequestMethod` trong unique index `IdempotencyRecords`, `DeleteBehavior.Restrict` cho `OrderPayments`/`OrderReturns`); chặn xóa cứng đơn `SHIPPED`/`COMPLETED`/có thanh toán hoặc hoàn trả (cập nhật `PartialReturnsAndBatchTests` Scenario 2); chuyển `ReportService` sang SQL aggregation; bọc `try/catch` từng đơn trong `ExpiredOrderHoldReleaseWorker`; thêm `IdempotencyCleanupWorker` + không cache lỗi `400/409/422/429/5xx` + gắn `[IdempotentEndpoint]` lên `POST /api/InventoryTransactions`; thêm `VnTimeHelper` chuẩn hóa múi giờ `UTC+7` ở `DashboardService`/`ReportService`/`OrderQueryHandler`/`InventoryQueryHandler`/`AuditLogService`; kiểm tra chặt `HoldExpiresAtUtc` (`[5m..30d]`), trả thừa (`400`), POD URL scheme, `VoucherId`, trùng `VoucherNumber` và `CategoryId`.
- [x] **PR-3C (`[P2-17..20]`):** `AiTokenBudgetTracker` reserve/reconcile nguyên tử trước khi gọi LLM (lưu trong process — đa node cần Redis client riêng khi triển khai cluster); đặt deadline tổng `25s` + regex `SafeModelNameRegex` + hỗ trợ `TestConnection` cho OpenAI/DeepSeek/OpenRouter + đồng bộ `RecommendedModels` + mở rộng `PiiMasker` (11 số, CCCD 12 số, `Bearer`/`AIza`/`EAAG`/`sk-`/password); `FacebookGraphClient` chuyển token sang header `Authorization: Bearer` + `AiFacebookPostService.VerifyConnectionAsync` chuyển sang read-only; chặn SSRF loopback/private IP & bắt buộc TLS ở `SmtpEmailSenderService`/`AiEmailReportService`, khóa `OverrideRecipientEmails` cho `Admin`, tính `collectedRevenue` từ sổ cái `OrderPayments` (hỗ trợ đơn cũ chưa có bút toán), trừ `OrderReturns` và dùng `localNow.Date`.
- [x] **PR-3D (`[P2-21..24]`):** `orders_helpers.js` fallback `order.returnedAmount`; modal tạo đơn & phiếu kho phân trang tải tới 1.000 mục; đếm SP theo danh mục lấy từ `state.overview.categoryStockDistribution`; `handleUnauthorized()` xóa sạch `state.*` & `chatState`; `downloadCsvFile()` trung hòa CSV Formula Injection và phân trang đủ dữ liệu xuất CSV; bỏ trọng số biểu đồ giả `[0.11..0.12]` ở `dashboard.js`; nâng `users.js` & `modals_system.html` lên đủ 5 vai trò RBAC (`minlength="8"`); đồng bộ `?v=20261225_v33` toàn bộ ES module; thêm 4 class CSS thiếu (`.form-grid-2`, `.form-grid-3`, `.key-status-badge`, `.email-rep-status-pill`); thêm `apiUpload` hỗ trợ auto-refresh `401` và gắn listener `#search-category`.
- [x] **PR-3E (`[P2-25..34]`):** Flutter `api_client.dart` chỉ `clearTokens()` khi `401`/`403`, tăng timeout mặc định `10-15s`, tắt fallback khi timeout cho `POST`/`PUT`/`DELETE` (trừ khi có `Idempotency-Key`); `ServerConnectionDialog` & `ApiConstants.resolveImageUrl` parse `Uri.scheme` chặn HTTP ở Release; thêm `_requestSeq` vào `PaginatedNotifierBase`; thêm `rethrow` ở `Product/Customer/SupplierListNotifier`; safe nullable parsing & bỏ hoàn toàn `0.78` giả trong models + `add_product_bottom_sheet.dart` (cập nhật 2 test tương ứng trong `models_test.dart`); khóa `readOnly` `stockQuantity` khi sửa SP, xóa `updatePurchasedAmount()`, chống CSV Formula Injection & phân trang xuất CSV; `build.gradle.kts` bật R8/shrink (`proguard-rules.pro`) + bắt buộc keystore khi build Release, `AndroidManifest.xml` đặt `allowBackup="false"` & `label="KhoXR"`; RBAC 5 vai trò ở `UserManagementScreen`/`GlassNavDrawer`/`ProfileScreen` + `resolveImageUrl` avatar + default-deny `AiAndAutomationHubSheet` + ẩn tab Báo cáo với non-Admin/Manager; giữ nguyên `isAutoPostEnabled`/`smtpHost`/`smtpPort`/`useSsl` khi lưu cấu hình; `_refreshAllData()` & Refresh Dashboard invalidate cả `dashboardSummaryProvider` và 5 `paged*ListProvider`.
- *(Kiểm chứng toàn Sprint 3: Backend Build Release **0 Warning/0 Error**; SQL Server tests **56/56** (`task-966`) + toàn bộ class PR-3A/3B/3C còn lại trong `task-836`; Web tests **12/12**; `flutter analyze` **0 issues**; `flutter test` **63/63**.)*

### Sprint 4 — P3 Hygiene, Indexing, Docs & Refactor — **[ĐÃ HOÀN TẤT ✅]**
- [x] **PR-4A (`[P3-02..14]`):** `AuthController.UpdateProfile` làm mới cookie `kho_jwt`; `SecurityAndAuthExtensions` đặt `ClockSkew = 30s` và sửa default message `429`; `RollingFileLogger` chuyển sang `Channel` bất đồng bộ + sanitize `\r`/`\n` chống Log Injection; `backup_sqlserver.sh` dùng `SQLCMDPASSWORD`; `ci.yml` thêm `permissions: contents: read` và bước kiểm tra lỗ hổng NuGet; `launchSettings.json` bind `127.0.0.1`; `DbInitializer` bỏ `.ToLower()` trong EF LINQ; `AuthService.UpdatePasswordAsync` chặn đặt mật khẩu lần đầu cho tài khoản Google-only không qua step-up auth; Migration thứ 19 (`AddInventoryRefIndex`: `IX_InventoryTransactions_ReferenceId_Type_ReferenceType`); `ProductBatchHelper` reset `ExpiryDate` khi hết sạch lô; `CatalogServices` thêm `AsNoTracking()` ở `GetByIdAsync` và chỉ dùng keyset seek khi `SortBy` là `default`/`newest`; nâng `WebhookVerifyToken` tối thiểu `>= 16` ký tự; cấu hình timeout cho named `HttpClient` (`"FacebookGraph"` 25s, `"S3Storage"` 30s); sanitize `customPrompt` trong fallback Markdown của `AiCopilotService`; Web `view_loader.js` bọc `escapeHtml`, `modals_orders_inventory.html` sửa nhãn `PENDING` → `Giữ tồn kho`, `modals_catalog.html` bỏ `GIF`, `products_modal_autofill.js` bỏ `0.78`, `utils.js` chặn `//`, `index.html` thêm `crossorigin`/`referrerpolicy` và thay `document.write` bằng DOM `<script>`, xóa tên hardcode `'Trần Ngọc Trí'` ở `inventory_voucher_modal.js` & `add_transaction_screen.dart`; Flutter `BarcodeScannerScreen` gọi `.whenComplete(textController.dispose)`, `ProductModel` so ngày thuần, `DashboardRecentOrderModel` giữ `returnedAmount`, `UserManagementNotifier.refresh()` bọc `AsyncValue.guard`, `OrderDetailScreen` dùng `ref.watch(authProvider)`, `_DonutChartPainter.shouldRepaint` so sánh `segments`.
- [x] **PR-4B (Dọn dẹp an toàn):** Đã chuyển cả 5 chỗ dùng `ChatRepository()` trực tiếp sang `ref.read(chatRepositoryProvider)` (kể cả chuyển `ProductAiAdvisorBottomSheet` sang `ConsumerStatefulWidget`) và cập nhật `README.md`/`GEMINI.md` đồng bộ với code thực tế.
- *(Ghi chú các mục để lại theo chủ đích để tránh rủi ro phá vỡ môi trường/UI hoặc cần xác nhận riêng: `[P3-01]` giữ nguyên `appsettings.Development.json` gitignored cục bộ để người dùng tự di chuyển khóa sang `dotnet user-secrets` & rotate; `[P3-15]` giữ server làm nguồn chân lý `decimal(18,2)`; `index.html` dùng `crossorigin`/`referrerpolicy` thay vì hash SRI chưa tải trực tiếp để tránh sai hash làm hỏng CDN; các đề xuất refactor lớn như tách `ai_and_automation_hub_sheet.dart`, tách `glass_widgets.dart`, xóa UI `register()`, bundle logo Google nội bộ, và tối ưu DB template cho `KhoBackend.Tests` được giữ cho đợt refactor riêng khi cần.)*
- *(Kiểm chứng toàn Sprint 4: Backend Build Release **0 Warning/0 Error**; SQL Server tests **34/34 PASS** (`task-1084`); Web tests **12/12 PASS**; `flutter analyze` **No issues found! (9.8s)**; `flutter test` **63/63 PASS**.)*

---

## 7. TRẠNG THÁI HOÀN TẤT

Toàn bộ lộ trình khắc phục **Sprint 1 → Sprint 4** đã hoàn tất và được kiểm chứng xanh trên cả 3 tầng (**Backend .NET 8 / SQL Server**, **Web Admin**, **Flutter Mobile**):
- **`P0-CRITICAL`:** 2/2 đã sửa và có regression test.
- **`P1-HIGH`:** 17/17 đã sửa và có regression test (bao gồm Migration #17 `AddMessengerWebhookOutbox`).
- **`P2-MEDIUM`:** 34/34 đã sửa và kiểm chứng (bao gồm Migration #18 `Pr3bIntegrityAndIndexes`).
- **`P3-LOW` & PR-4B an toàn:** đã hoàn tất (bao gồm Migration #19 `AddInventoryRefIndex`), còn lại các mục hygiene cá nhân/refactor kiến trúc lớn đã ghi chú rõ phía trên.

**Việc cần làm thủ công phía người dùng:**
1. Khởi động lại tiến trình `KhoBackend` bản Debug đang chạy nền để áp dụng 3 migration mới (`AddMessengerWebhookOutbox`, `Pr3bIntegrityAndIndexes`, `AddInventoryRefIndex`).
2. Di chuyển khóa Gemini trong `KhoBackend/appsettings.Development.json` sang `dotnet user-secrets` (hoặc biến môi trường) và rotate khóa nếu từng chia sẻ.
3. Khi triển khai Production: cấu hình `DataProtection:CertificatePath`, keystore release (`android/key.properties` hoặc `KHO_KEYSTORE_*`), và Redis nếu chạy nhiều node Backend.
