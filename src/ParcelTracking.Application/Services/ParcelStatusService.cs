using Microsoft.EntityFrameworkCore;
using ParcelTracking.Application.Data;
using ParcelTracking.Application.DTOs.Addresses;
using ParcelTracking.Application.DTOs.Parcels;
using ParcelTracking.Application.Results;
using ParcelTracking.Domain.Entities;
using ParcelTracking.Domain.Enums;
using ParcelTracking.Domain.Rules;

namespace ParcelTracking.Application.Services;

public class ParcelStatusService : IParcelStatusService
{
    private readonly IParcelTrackingDbContext _db;

    public ParcelStatusService(IParcelTrackingDbContext db)
    {
        _db = db;
    }

    public async Task<StatusTransitionResult> TransitionStatusAsync(
        int parcelId, ParcelStatus newStatus)
    {
        var parcel = await _db.Parcels
            .Include(p => p.ShipperAddress)
            .Include(p => p.RecipientAddress)
            .Include(p => p.ContentItems)
            .FirstOrDefaultAsync(p => p.Id == parcelId);

        if (parcel is null)
        {
            return StatusTransitionResult.NotFound(parcelId);
        }

        if (ParcelStatusRules.IsTerminal(parcel.Status))
        {
            return StatusTransitionResult.TerminalState(parcel.Status);
        }

        if (!ParcelStatusRules.CanTransition(parcel.Status, newStatus))
        {
            return StatusTransitionResult.InvalidTransition(
                parcel.Status,
                newStatus,
                ParcelStatusRules.GetAllowedTransitions(parcel.Status));
        }

        parcel.Status = newStatus;
        parcel.UpdatedAt = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync();

        return StatusTransitionResult.Success(MapToParcelDto(parcel));
    }

    // NOTE: Mapping methods copied from ParcelService for demonstration purposes.
    // In production, this service is not intended to be used directly by controllers.
    // Instead, use the main ParcelService which already provides proper DTO mapping.
    private static ParcelDto MapToParcelDto(Parcel parcel)
    {
        return new ParcelDto
        {
            Id = parcel.Id,
            TrackingNumber = parcel.TrackingNumber,
            ShipperAddress = MapToAddressDto(parcel.ShipperAddress),
            RecipientAddress = MapToAddressDto(parcel.RecipientAddress),
            ServiceType = parcel.ServiceType,
            Status = parcel.Status,
            Description = parcel.Description ?? string.Empty,
            Weight = new WeightDto
            {
                Value = parcel.Weight,
                Unit = parcel.WeightUnit
            },
            Dimensions = new DimensionsDto
            {
                Length = parcel.Length,
                Width = parcel.Width,
                Height = parcel.Height,
                Unit = parcel.DimensionUnit
            },
            DeclaredValue = new DeclaredValueDto
            {
                Amount = parcel.DeclaredValue,
                Currency = parcel.Currency
            },
            ContentItems = parcel.ContentItems.Select(MapToContentItemDto).ToList(),
            EstimatedDeliveryDate = parcel.EstimatedDeliveryDate ?? DateTimeOffset.MinValue,
            DeliveredAt = parcel.ActualDeliveryDate,
            CreatedAt = parcel.CreatedAt
        };
    }

    private static AddressDto MapToAddressDto(Address address)
    {
        return new AddressDto
        {
            Id = address.Id,
            Street1 = address.Street1,
            Street2 = address.Street2,
            City = address.City,
            State = address.State,
            PostalCode = address.PostalCode,
            CountryCode = address.CountryCode,
            IsResidential = address.IsResidential,
            ContactName = address.ContactName,
            CompanyName = address.CompanyName,
            Phone = address.Phone,
            Email = address.Email
        };
    }

    private static ContentItemDto MapToContentItemDto(ParcelContentItem item)
    {
        return new ContentItemDto
        {
            HsCode = item.HsCode,
            Description = item.Description,
            Quantity = item.Quantity,
            UnitValue = item.UnitValue,
            Currency = item.Currency,
            Weight = item.Weight,
            WeightUnit = item.WeightUnit,
            CountryOfOrigin = item.CountryOfOrigin
        };
    }
}
