/*
 File: backend/src/Nabz.Domain/Entities/User.cs
 Description: حساب ورود و نقش‌ها؛ هویت از Person؛ تخصص اختیاری برای صف بالینی
 Parent Dependencies: EntityBase, Person
 */

using Nabz.Domain.Common;

namespace Nabz.Domain.Entities;

public class User : EntityBase
{
    public Guid PersonId { get; set; }
    public Person Person { get; set; } = null!;
    public bool IsActive { get; set; } = true;
    public DateTime? LastLoginAt { get; set; }

    /// <summary>کد کوتاه تخصص برای affinity صف Clinical (مثلاً cardio/gp/gyn)؛ از JWT خوانده نمی‌شود.</summary>
    public string? SpecialtyCode { get; set; }

    /// <summary>ترجیحات UI کاربر (مثلاً fontScale) — JSON سبک؛ بدون ستون جدا برای هر کلید.</summary>
    public string? UiPrefsJson { get; set; }

    public ICollection<UserRoleAssignment> Roles { get; set; } = new List<UserRoleAssignment>();
}
