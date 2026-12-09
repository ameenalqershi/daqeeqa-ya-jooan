namespace Daqeeqa.Application.Identity;

public sealed record CustomerDirectorySearchResult(AccountOutcome Outcome,AccountPage? Page=null);

public static class CustomerDirectorySearchRules
{
    public static bool TryNormalize(string? input,out string term)
    {
        term=input?.Trim()??"";
        return term.Length is >0 and <=100 && input is not null && !input.Any(char.IsControl);
    }

    public static string LiteralPattern(string term)=>"%"+term.Replace("\\","\\\\").Replace("%","\\%").Replace("_","\\_")+"%";
}

public interface ICustomerDirectorySearch
{
    Task<CustomerDirectorySearchResult> SearchAsync(Guid actorId,string? search,int offset,int pageSize,CancellationToken ct);
}
