namespace Daqeeqa.Domain.Identity;

public sealed class StaffLoginAttempt
{
    private StaffLoginAttempt() { }
    public StaffLoginAttempt(string subjectDigest, DateTimeOffset now)
    {
        if (subjectDigest is not { Length: 64 } || !subjectDigest.All(Uri.IsHexDigit))
            throw new ArgumentException("Invalid subject digest.");
        SubjectDigest = subjectDigest; CreatedAt = now;
    }
    public Guid Id { get; private set; } = Guid.NewGuid();
    public uint Version { get; private set; }
    public string SubjectDigest { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
}
