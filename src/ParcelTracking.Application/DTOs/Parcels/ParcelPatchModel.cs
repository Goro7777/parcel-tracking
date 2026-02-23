using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Application.DTOs.Parcels;

public class ParcelPatchModel
{
    public ParcelStatus? Status { get; set; }
    public string? Description { get; set; }
    public ServiceType? ServiceType { get; set; }
}
