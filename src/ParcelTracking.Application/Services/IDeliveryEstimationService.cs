using ParcelTracking.Application.DTOs.DeliveryEstimation;
using ParcelTracking.Domain.Entities;

namespace ParcelTracking.Application.Services;

public interface IDeliveryEstimationService
{
    DeliveryEstimateResult Calculate(Parcel parcel);
    DeliveryEstimateResult Recalculate(Parcel parcel, DateOnly fromDate);
}
