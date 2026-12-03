using System.IdentityModel.Tokens.Jwt;
using KhoBackend.DTOs.Auth;
using KhoBackend.Helpers;
using KhoBackend.Services.Implementations;
using Microsoft.EntityFrameworkCore;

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

        [Fact]
        public async Task LoginAsync_LocksAccountAfter5FailedAttempts_AndResetsAfterLockoutExpires()
        {
            await using var db = new SqlServerTestDb();
            try
            {
                await db.InitializeAsync();
                var audit = new AuditLogService(db.Context);
                var authService = new AuthService(db.Context, SqlServerTestDb.CreateTestConfiguration(), audit);

                await authService.RegisterAsync(new RegisterOrCreateUserDto
                {
                    Name = "Lockout User",
                    Email = "lockout@kho.vn",
                    Password = "RightPassword1!",
                    Role = "Admin"
                });

                for (int i = 1; i <= 4; i++)
                {
                    var fail = await authService.LoginAsync(new LoginRequestDto
                    {
                        Email = "lockout@kho.vn",
                        Password = "WrongPassword!"
                    });
                    Assert.False(fail.Success);
                    Assert.Equal(400, fail.StatusCode);
                }

                var fifth = await authService.LoginAsync(new LoginRequestDto
                {
                    Email = "lockout@kho.vn",
                    Password = "WrongPassword!"
                });
                Assert.False(fifth.Success);
                Assert.Equal(429, fifth.StatusCode);

                // Even correct password is blocked while locked out
                var blockedEvenCorrect = await authService.LoginAsync(new LoginRequestDto
                {
                    Email = "lockout@kho.vn",
                    Password = "RightPassword1!"
                });
                Assert.False(blockedEvenCorrect.Success);
                Assert.Equal(429, blockedEvenCorrect.StatusCode);

                // Simulate lockout expiration
                var user = await db.Context.Users.FirstAsync(u => u.Email == "lockout@kho.vn");
                user.LockoutEndUtc = DateTime.UtcNow.AddMinutes(-1);
                await db.Context.SaveChangesAsync();

                var okAfterExpiry = await authService.LoginAsync(new LoginRequestDto
                {
                    Email = "lockout@kho.vn",
                    Password = "RightPassword1!"
                });
                Assert.True(okAfterExpiry.Success);

                var refreshed = await db.Context.Users.AsNoTracking().FirstAsync(u => u.Email == "lockout@kho.vn");
                Assert.Equal(0, refreshed.FailedLoginCount);
                Assert.Null(refreshed.LockoutEndUtc);

                // Verify JWT includes tv claim and <= 12h expiry
                var handler = new JwtSecurityTokenHandler();
                var jwt = handler.ReadJwtToken(okAfterExpiry.Data!.Token);
                Assert.Equal("1", jwt.Claims.First(c => c.Type == "tv").Value);
                Assert.True(jwt.ValidTo <= DateTime.UtcNow.AddHours(12).AddMinutes(2));
            }
            finally
            {
                await db.DisposeAsync();
            }
        }

        [Fact]
        public async Task UserService_ProtectsLastActiveAdmin_WithoutHardcodedEmail()
        {
            await using var db = new SqlServerTestDb();
            try
            {
                await db.InitializeAsync();
                var audit = new AuditLogService(db.Context);
                var userService = new UserService(db.Context, audit);

                var admin1Res = await userService.CreateUserAsync(new RegisterOrCreateUserDto
                {
                    Name = "Admin One",
                    Email = "admin1@company.vn",
                    Password = "AdminPassword1!",
                    Role = "Admin"
                }, "system", "System");
                Assert.True(admin1Res.Success);
                var admin1Id = admin1Res.Data!.User.Id;

                // Last active admin cannot be demoted, locked, or deleted by another actor
                var demoteLast = await userService.UpdateUserRoleAsync(admin1Id, new UpdateUserRoleDto { Role = "Employee" }, 999, "sys", "Sys");
                Assert.False(demoteLast.Success);
                Assert.Equal(400, demoteLast.StatusCode);

                var lockLast = await userService.UpdateUserStatusAsync(admin1Id, false, 999, "sys", "Sys");
                Assert.False(lockLast.Success);
                Assert.Equal(400, lockLast.StatusCode);

                var deleteLast = await userService.DeleteUserAsync(admin1Id, 999, "sys", "Sys");
                Assert.False(deleteLast.Success);
                Assert.Equal(400, deleteLast.StatusCode);

                // Create second active admin -> now admin1 can be demoted
                var admin2Res = await userService.CreateUserAsync(new RegisterOrCreateUserDto
                {
                    Name = "Admin Two",
                    Email = "admin2@company.vn",
                    Password = "AdminPassword2!",
                    Role = "Admin"
                }, "admin1@company.vn", "Admin One");
                Assert.True(admin2Res.Success);

                var demoteOk = await userService.UpdateUserRoleAsync(admin1Id, new UpdateUserRoleDto { Role = "Employee" }, admin2Res.Data!.User.Id, "admin2@company.vn", "Admin Two");
                Assert.True(demoteOk.Success);
            }
            finally
            {
                await db.DisposeAsync();
            }
        }
    }
}
