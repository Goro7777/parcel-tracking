namespace ParcelTracking.Application.Utilities;

public static class TrackingNumberGenerator
{
    private const string Prefix = "PKT";
    private const string Characters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
    private const int RandomLength = 12;

    public static string Generate()
    {
        return Prefix + RandomString(RandomLength);
    }

    private static string RandomString(int length)
    {
        var chars = new char[length];
        for (var i = 0; i < length; i++)
        {
            chars[i] = Characters[Random.Shared.Next(Characters.Length)];
        }
        return new string(chars);
    }
}
