/*
 File: backend/src/Nabz.Domain/Entities/HisExternalValueMap.cs
 Description: نگاشت عمومی مقدار خام HIS به کد نبض (جنسیت، تاهل، رده، واحد، …)
 Parent Dependencies: EntityBase, Clinic
 */

using Nabz.Domain.Common;

namespace Nabz.Domain.Entities;

/// <summary>
/// مپینگ per کلینیک برای هر مفهوم انتخابی HIS.
/// DomainKey: gender | marital_status | job_category | department | …
/// </summary>
public class HisExternalValueMap : EntityBase
{
    public Guid ClinicId { get; set; }
    public Clinic Clinic { get; set; } = null!;
    /// <summary>کلید دامنه — HisValueMapDomains</summary>
    public string DomainKey { get; set; } = string.Empty;
    /// <summary>مقدار خام از HIS (مثلاً 1، Male، کد داخلی بیمارستان)</summary>
    public string ExternalValue { get; set; } = string.Empty;
    /// <summary>کد/برچسب داخلی نبض</summary>
    public string NabzValue { get; set; } = string.Empty;
}
