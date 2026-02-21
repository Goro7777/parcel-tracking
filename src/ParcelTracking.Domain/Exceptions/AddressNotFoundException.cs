namespace ParcelTracking.Domain.Exceptions;

public class AddressNotFoundException : Exception
{
    public int AddressId { get; }

    public AddressNotFoundException(int id)
        : base($"Address with ID '{id}' was not found.")
    {
        AddressId = id;
    }
}
