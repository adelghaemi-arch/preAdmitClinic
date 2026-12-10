/*
 File: backend/src/Nabz.Application/Identity/RosterCompleteness.cs
 Description: گیت تکمیل رستر — تا داده کامل نباشد فعالیت (SMS/پذیرش) مجاز نیست
 Parent Dependencies: IranMobile, IranNationalId, Person
 */

using Nabz.Domain.Entities;

namespace Nabz.Application.Identity;

public static class RosterCompleteness
{
    public static IReadOnlyList<string> MissingFields(
        string? firstName, string? lastName, string? nationalId, string? mobile, string? gender)
    {
        var missing = new List<string>();
        if ((firstName ?? "").Trim().Length < 2) missing.Add("نام");
        if ((lastName ?? "").Trim().Length < 2) missing.Add("نام‌خانوادگی");
        var nid = IranNationalId.Normalize(nationalId);
        if (!IranNationalId.IsValid(nid)) missing.Add("کدملی");
        var phone = IranMobile.Normalize(mobile);
        if (!IranMobile.IsValid(phone)) missing.Add("موبایل");
        var g = (gender ?? "").Trim();
        if (g is not ("مرد" or "زن")) missing.Add("جنسیت");
        return missing;
    }

    public static bool IsActivityReady(
        string? firstName, string? lastName, string? nationalId, string? mobile, string? gender)
        => MissingFields(firstName, lastName, nationalId, mobile, gender).Count == 0;

    public static IReadOnlyList<string> MissingFields(Person person)
        => MissingFields(person.FirstName, person.LastName, person.NationalId, person.Mobile, person.Gender);

    public static bool IsActivityReady(Person person)
        => MissingFields(person).Count == 0;
}
