using KhoBackend.DTOs.Auth;
using KhoBackend.Helpers;
using KhoBackend.Services.Implementations;

namespace KhoBackend.Tests
{
    public class AuthServiceAndPasswordHelperTests
    {
        [Fact]
        public void PasswordHelper_HashAndVerify_WorksCorrectly()
        {
            const string raw = "MatKhau@123";
            var hash1 = PasswordHelper.HashPassword(raw);
            var hash2 = PasswordHelper.HashPassword(raw);

            Assert.NotEqual(raw, hash1);
            Assert.NotEqual(hash1, hash2);
            Assert.True(PasswordHelper.VerifyPassword(raw, hash1));
            Assert.False(PasswordHelper.VerifyPassword("SaiMatKhau", hash1));
        }

        [Fact]
        public async Task LoginAsync_ValidCredentials_ReturnsTokenAndSafeUserDto()
        {
            await using var db = new SqlServerTestDb();
            try
            {
                await db.InitializeAsync();
                var audit = new AuditLogService(db.Context);
                var authService = new AuthService(db.Context, SqlServerTestDb.CreateTestConfiguration(), audit);

                await authService.RegisterAsync(new RegisterOrCreateUserDto
                {
                    Name = "Nhân viên Test",
                    Email = "staff@kho.vn",
                    Password = "Password123",
                    Role = "Employee"
                });

                var loginResult = await authService.LoginAsync(new LoginRequestDto
                {
                    Email = "staff@kho.vn",
                    Password = "Password123"
                });

                Assert.True(loginResult.Success);
                Assert.NotNull(loginResult.Data);
                Assert.False(string.IsNullOrWhiteSpace(loginResult.Data!.Token));
                Assert.Equal("staff@kho.vn", loginResult.Data.User.Email);

                var propNames = typeof(UserResponseDto).GetProperties().Select(p => p.Name).ToList();
                Assert.DoesNotContain("Password", propNames);
                Assert.DoesNotContain("PasswordHash", propNames);
            }
            finally
            {
                await db.DisposeAsync();
            }
        }

        [Fact]
        public async Task LoginAsync_WrongPassword_Returns400()
        {
            await using var db = new SqlServerTestDb();
            try
            {
                await db.InitializeAsync();
                var audit = new AuditLogService(db.Context);
                var authService = new AuthService(db.Context, SqlServerTestDb.CreateTestConfiguration(), audit);

                await authService.RegisterAsync(new RegisterOrCreateUserDto
                {
                    Name = "Admin Test",
                    Email = "admin@kho.vn",
                    Password = "CorrectPassword",
                    Role = "Admin"
                });

                var loginResult = await authService.LoginAsync(new LoginRequestDto
                {
                    Email = "admin@kho.vn",
                    Password = "WrongPassword"
                });

                Assert.False(loginResult.Success);
                Assert.Equal(400, loginResult.StatusCode);
            }
            finally
            {
                await db.DisposeAsync();
            }
        }

        [Fact]
        public async Task UpdatePasswordAsync_ValidCurrentPassword_ChangesPassword()
        {
            await using var db = new SqlServerTestDb();
            try
            {
                await db.InitializeAsync();
                var audit = new AuditLogService(db.Context);
                var authService = new AuthService(db.Context, SqlServerTestDb.CreateTestConfiguration(), audit);

                var reg = await authService.RegisterAsync(new RegisterOrCreateUserDto
                {
                    Name = "User ChangePass",
                    Email = "changepass@kho.vn",
                    Password = "OldPassword1",
                    Role = "Employee"
                });

                var changeResult = await authService.UpdatePasswordAsync(reg.Data!.User.Id, new ChangePasswordDto
                {
                    CurrentPassword = "OldPassword1",
                    NewPassword = "NewPassword2"
                });

                Assert.True(changeResult.Success);

                var loginOld = await authService.LoginAsync(new LoginRequestDto { Email = "changepass@kho.vn", Password = "OldPassword1" });
                var loginNew = await authService.LoginAsync(new LoginRequestDto { Email = "changepass@kho.vn", Password = "NewPassword2" });
                Assert.False(loginOld.Success);
                Assert.True(loginNew.Success);
            }
            finally
            {
                await db.DisposeAsync();
            }
        }
    }
}
