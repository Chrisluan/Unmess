namespace Unmess.Application.Common;

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string hash);
}

public interface IRealtimePublisher
{
    Task ToCompanyAsync(int companyId, string eventName, object payload, CancellationToken cancellationToken = default);
    Task ToAllAsync(string eventName, object payload, CancellationToken cancellationToken = default);
    Task ToGroupAsync(string group, string eventName, object payload, CancellationToken cancellationToken = default);
    Task ToRoomsAsync(IReadOnlyCollection<string> rooms, string eventName, object payload, CancellationToken cancellationToken = default);
}

public static class RealtimeRooms
{
    public static string Company(int companyId) => $"company-{companyId}";
    public static string Notification(int companyId) => $"company-{companyId}-notification";
    public static string Status(int companyId, string status) => $"company-{companyId}-status-{status}";
    public static string Ticket(int companyId, string ticketId) => $"company-{companyId}-ticket-{ticketId}";
    public static string Ticket(int companyId, int ticketId) => Ticket(companyId, ticketId.ToString(System.Globalization.CultureInfo.InvariantCulture));
    public static string User(int companyId, int userId) => $"company-{companyId}-user-{userId}";
    public static string ComValores(int companyId) => $"company-{companyId}-com-valores";
    public static string SemValores(int companyId) => $"company-{companyId}-sem-valores";
}

public sealed record Paged<T>(IReadOnlyList<T> Items, int Count, bool HasMore);

public static class Paging
{
    public const int PageSize = 20;

    public static int Offset(string? pageNumber, int pageSize = PageSize) =>
        pageSize * (Math.Max(1, int.TryParse(pageNumber, out var page) ? page : 1) - 1);
}
