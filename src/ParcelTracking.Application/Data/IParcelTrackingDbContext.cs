using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using ParcelTracking.Domain.Entities;

namespace ParcelTracking.Application.Data;

public interface IParcelTrackingDbContext
{
    DbSet<Parcel> Parcels { get; }
    DbSet<Address> Addresses { get; }
    DbSet<TrackingEvent> TrackingEvents { get; }
    DbSet<ParcelContentItem> ParcelContentItems { get; }
    DbSet<DeliveryConfirmation> DeliveryConfirmations { get; }
    DbSet<ParcelWatcher> ParcelWatchers { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
    int SaveChanges();
    EntityEntry<T> Entry<T>(T entity) where T : class;
}
