# Hướng dẫn Triển khai KhoXR 24/7 trên VPS Ubuntu (Docker Compose + Nginx + Let's Encrypt)

Bộ cấu hình này chạy trọn bộ **SQL Server 2022 + ASP.NET Core 8 (`KhoBackend` + Web Admin) + Nginx Reverse Proxy + SSL Let's Encrypt tự gia hạn**. Tắt máy tính cá nhân vẫn truy cập 24/7 từ mọi thiết bị và App Flutter.

---

## 1. Yêu cầu trước khi bắt đầu
- **VPS Ubuntu 22.04 hoặc 24.04 LTS** — tối thiểu **2 vCPU / 4 GB RAM / 40 GB SSD** *(SQL Server 2022 được giới hạn `MSSQL_MEMORY_LIMIT_MB=2048` trong `docker-compose.prod.yml` để không tràn RAM)*.
- **1 tên miền (domain/subdomain)** — ví dụ `kho.tenmien.vn`.
- Tạo bản ghi DNS **`A`**:
  - Host/Name: `kho` (hoặc `@`)
  - Value: `<IP_PUBLIC_CUA_VPS>`
  - *(Nếu dùng DNS Cloudflare, tạm để **DNS only / đám mây xám** khi xin SSL lần đầu.)*

---

## 2. Cấu hình bảo mật Firewall & cài Docker trên VPS
SSH vào VPS rồi chạy:

```bash
# Chỉ mở SSH (22), HTTP (80) và HTTPS (443) — TUYỆT ĐỐI KHÔNG mở 1433 hay 5187
sudo ufw allow OpenSSH
sudo ufw allow 80/tcp
sudo ufw allow 443/tcp
sudo ufw enable

# Cài Docker Engine + Docker Compose v2
curl -fsSL https://get.docker.com | sh
sudo usermod -aG docker "$USER"
# Đăng xuất rồi SSH lại (hoặc chạy: newgrp docker)
```

---

## 3. Tải mã nguồn, cấu hình `.env` và chạy 1 lệnh triển khai
```bash
git clone https://github.com/tri319/Kho.git /opt/khoxr
cd /opt/khoxr
cp .env.example .env

# Sinh khóa ngẫu nhiên mạnh (>= 32 ký tự)
openssl rand -base64 48   # dán vào JWT_SECRET_KEY
openssl rand -base64 24   # gợi ý mật khẩu mạnh cho SA_PASSWORD & KHO_BOOTSTRAP_ADMIN_PASSWORD

nano .env
```

Điền đầy đủ các biến bắt buộc trong `.env`:
- `DOMAIN=kho.tenmien.vn` *(chỉ hostname, KHÔNG kèm `https://`)*
- `CERTBOT_EMAIL=email-cua-ban@gmail.com`
- `SA_PASSWORD=...` *(chữ hoa, chữ thường, số, ký tự đặc biệt)*
- `JWT_SECRET_KEY=...` *(≥ 32 ký tự)*
- `KHO_BOOTSTRAP_ADMIN_USER=admin@tenmien.vn`
- `KHO_BOOTSTRAP_ADMIN_PASSWORD=...`
- `MSSQL_MEMORY_LIMIT_MB=2048` *(nếu VPS ≥ 8 GB RAM có thể nâng lên `4096`)*

Chạy script triển khai (tự động build Docker, xin SSL Let's Encrypt lần đầu, bật HTTPS + auto-renew + kiểm tra `/health/ready`):

```bash
chmod +x scripts/deploy_vps.sh scripts/backup_sqlserver.sh
bash scripts/deploy_vps.sh
```

> Sau khi chạy xong, mở `https://kho.tenmien.vn` là vào Web Admin ngay (Swagger tự tắt `404`, `/metrics` bị chặn công khai `403`, SQL Server `1433` chỉ bind `127.0.0.1`).

---

## 4. (Tùy chọn) Di chuyển dữ liệu hiện tại từ Windows lên VPS
Nếu muốn giữ nguyên sản phẩm, đơn hàng, tài khoản, ảnh upload và khóa mã hóa từ máy cá nhân:

1. **Trên Windows (tạo bản backup `.bak`):**
   ```powershell
   .\scripts\backup_sqlserver.ps1 -ServerInstance "localhost" -DatabaseName "KhoAppDB" -BackupDir "D:\Backups\KhoXR"
   ```
2. **Copy lên VPS qua `scp`:**
   ```powershell
   scp D:\Backups\KhoXR\KhoAppDB_*.bak root@<IP_VPS>:/tmp/KhoAppDB.bak
   scp -r KhoBackend\keys root@<IP_VPS>:/tmp/khoxr_keys
   scp -r KhoBackend\wwwroot\uploads root@<IP_VPS>:/tmp/khoxr_uploads
   ```
3. **Trên VPS (restore DB + copy volumes với đúng quyền non-root `UID 1654`):**
   ```bash
   cd /opt/khoxr
   source .env

   # Restore SQL Server database
   docker cp /tmp/KhoAppDB.bak khoxr-sqlserver:/tmp/KhoAppDB.bak
   docker exec -e SQLCMDPASSWORD="${SA_PASSWORD}" khoxr-sqlserver \
     /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -C -Q \
     "ALTER DATABASE [KhoAppDB] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; RESTORE DATABASE [KhoAppDB] FROM DISK = N'/tmp/KhoAppDB.bak' WITH REPLACE; ALTER DATABASE [KhoAppDB] SET MULTI_USER;"

   # Copy DataProtection key ring & uploaded images (UID 1654 = user 'app' trong container .NET)
   docker cp /tmp/khoxr_keys/. khoxr-backend:/app/keys/
   docker cp /tmp/khoxr_uploads/. khoxr-backend:/app/wwwroot/uploads/
   docker exec -u 0 khoxr-backend chown -R 1654:1654 /app/keys /app/wwwroot/uploads
   docker exec -u 0 khoxr-backend chmod 700 /app/keys

   # Khởi động lại backend để áp dụng migration mới (nếu có) và nạp lại key ring
   docker compose -f docker-compose.yml -f docker-compose.prod.yml restart khobackend
   rm -rf /tmp/KhoAppDB.bak /tmp/khoxr_keys /tmp/khoxr_uploads
   ```

---

## 5. Kết nối đầy đủ các dịch vụ bên ngoài & App Flutter
1. **Google Sign-In Web:** Mở [Google Cloud Console – Credentials](https://console.cloud.google.com/apis/credentials) → Web OAuth Client `859134073878-...` → thêm `https://kho.tenmien.vn` vào **Authorized JavaScript origins**.
2. **Google Sign-In Android:** Thêm Android OAuth Client (`vn.tri319.kho`) với SHA-1 của keystore debug và/hoặc keystore release.
3. **Facebook Messenger Webhook:** Đặt Callback URL thành `https://kho.tenmien.vn/api/messenger/webhook`.
4. **Email báo cáo tự động & Gemini AI:** Cấu hình trực tiếp trên Web Admin (`Tài khoản` → `Trung tâm Cấu hình AI & Tự động hóa`).
5. **App Flutter:**
   - Dùng ngay: mở App → bấm **`Máy chủ`** → nhập `https://kho.tenmien.vn` → Kiểm tra & Lưu.
   - Build APK Release cố định domain:
     ```bash
     flutter build apk --release --dart-define=API_BASE_URL=https://kho.tenmien.vn
     ```
     *(Nhớ cấu hình `android/key.properties` hoặc biến môi trường `KHO_KEYSTORE_*` khi build Release.)*

---

## 6. Backup tự động & Cập nhật phiên bản mới
- **Backup DB mỗi ngày lúc 02:00 sáng (`crontab -e`):**
  ```cron
  0 2 * * * cd /opt/khoxr && SQL_CONTAINER_NAME=khoxr-sqlserver bash scripts/backup_sqlserver.sh >> /var/log/khoxr-backup.log 2>&1
  ```
- **Cập nhật code mới từ GitHub:**
  ```bash
  cd /opt/khoxr && git pull && bash scripts/deploy_vps.sh
  ```
