using System.Text;

namespace ParcelTracking.Application.Helpers;

public static class CursorHelper
{
    public static string Encode(string sortField, string sortValue, int id)
    {
        var raw = $"{sortField}|{sortValue}|{id}";
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(raw));
    }

    public static (string SortField, string SortValue, int Id) Decode(string cursor)
    {
        var raw = Encoding.UTF8.GetString(
            Convert.FromBase64String(cursor));
        var parts = raw.Split('|', 3);
        return (parts[0], parts[1], int.Parse(parts[2]));
    }

    public static bool TryDecode(string cursor, out string sortField, out string sortValue, out int id)
    {
        sortField = string.Empty;
        sortValue = string.Empty;
        id = 0;

        try
        {
            var raw = Encoding.UTF8.GetString(Convert.FromBase64String(cursor));
            var parts = raw.Split('|', 3);

            if (parts.Length != 3 || !int.TryParse(parts[2], out id))
                return false;

            sortField = parts[0];
            sortValue = parts[1];
            return true;
        }
        catch
        {
            return false;
        }
    }
}
