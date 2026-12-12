/*
 File: backend/tests/Nabz.Infrastructure.Tests/UseCases/Platform/UcPlt18_UiPrefsTests.cs
 Description: UC-PLT-18 — مقیاس فونت در UiPrefsJson پروفایل کاربر
 Parent Dependencies: AuthServiceFactory, AuthService
 */

using Nabz.Domain.Entities;
using Nabz.Domain.Enums;
using Nabz.Infrastructure.Services;
using Nabz.Infrastructure.Tests.Support;

namespace Nabz.Infrastructure.Tests.UseCases.Platform;

[Trait("UC", "UC-PLT-18")]
public sealed class UcPlt18_UiPrefsTests
{
    [Fact]
    public async Task UC_PLT_18_UpdateUiPrefs_PersistsFontScale_AndClamps()
    {
        var factory = new AuthServiceFactory();
        var clinicId = Guid.NewGuid();
        factory.Store.Clinics.Add(new Clinic
        {
            Id = clinicId,
            Name = "کلینیک تست",
            IsCurrentTenant = true,
            Status = ClinicStatus.Active
        });
        var person = TestIdentityHelper.AddPerson(factory.Store, "09120001122", "علی", "تست", "0012345678");
        var user = TestIdentityHelper.AddUser(factory.Store, person);
        factory.Store.Roles.Add(new UserRoleAssignment { UserId = user.Id, Role = AppRole.Specialist, ClinicId = clinicId });
        var auth = factory.Create();

        var me1 = await auth.UpdateUiPrefsAsync(user.Id, 1.25);
        Assert.NotNull(me1);
        Assert.Equal(1.25, me1!.FontScale);
        Assert.Contains("1.25", user.UiPrefsJson, StringComparison.Ordinal);

        var me2 = await auth.GetMeAsync(user.Id);
        Assert.Equal(1.25, me2!.FontScale);

        // خارج از بازه → سقف ۲۰۰٪
        var me3 = await auth.UpdateUiPrefsAsync(user.Id, 9.9);
        Assert.Equal(2.0, me3!.FontScale);
    }

    [Theory]
    [InlineData(0.88, 0.9)]
    [InlineData(1.0, 1.0)]
    [InlineData(1.12, 1.1)]
    [InlineData(1.27, 1.25)]
    [InlineData(1.99, 2.0)]
    [InlineData(3.0, 2.0)]
    public void UC_PLT_18_ClampFontScale_ClampsContinuousRange(double raw, double expected)
    {
        Assert.Equal(expected, AuthService.ClampFontScale(raw));
    }
}
