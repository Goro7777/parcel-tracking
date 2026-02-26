using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Application.DTOs.Parcels;

public class ReportExceptionRequest
{
    public ExceptionReason Reason { get; set; }
}
