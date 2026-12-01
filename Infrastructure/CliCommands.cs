using BobSite.Data;
using BobSite.Services;
using Microsoft.EntityFrameworkCore;

namespace BobSite.Infrastructure;

/// <summary>
/// Server-side admin commands, run instead of the web server:
///   dotnet run -- add-band --name "The Rumkicks" --slug rumkicks --domains rumkicks.com,www.rumkicks.com --languages en,de
///   dotnet run -- create-invite --band rumkicks [--email someone@example.com] [--days 7]
///   dotnet run -- list-bands
/// </summary>
public static class CliCommands
{
    private static readonly string[] Commands = ["add-band", "create-invite", "list-bands"];

    public static bool IsCommand(string[] args) => args.Length > 0 && Commands.Contains(args[0]);

    public static async Task<int> RunAsync(WebApplication app, string[] args)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<AppDbContext>();
        await db.Database.MigrateAsync();

        var options = ParseOptions(args.Skip(1).ToArray());
        try
        {
            switch (args[0])
            {
                case "add-band":
                {
                    var name = Required(options, "name");
                    var slug = options.GetValueOrDefault("slug") ?? name.ToLowerInvariant().Replace(' ', '-');
                    var band = await services.GetRequiredService<BandProvisioning>().CreateBandAsync(
                        name, slug, SplitList(Required(options, "domains")), SplitList(options.GetValueOrDefault("languages") ?? "en"));
                    Console.WriteLine($"Created band '{band.Name}' (id {band.Id}, slug {band.Slug}).");
                    Console.WriteLine($"Create the first admin with: create-invite --band {band.Slug}");
                    return 0;
                }
                case "create-invite":
                {
                    var slug = Required(options, "band");
                    var band = await db.Bands.Include(b => b.Domains).FirstOrDefaultAsync(b => b.Slug == slug)
                               ?? throw new InvalidOperationException($"No band with slug '{slug}'.");
                    var days = int.TryParse(options.GetValueOrDefault("days"), out var d) ? d : 7;
                    var (invite, code) = await services.GetRequiredService<InviteService>()
                        .CreateAsync(band.Id, options.GetValueOrDefault("email"), TimeSpan.FromDays(days), null);

                    var host = band.Domains.Select(x => x.HostName).FirstOrDefault() ?? "your-band-domain";
                    var adminPath = app.Configuration.GetValue("Admin:Path", "admin");
                    Console.WriteLine($"Invite created, expires {invite.ExpiresUtc:u}. This link is shown once only:");
                    Console.WriteLine($"https://{host}/{adminPath}/account/register?code={code}");
                    return 0;
                }
                case "list-bands":
                {
                    foreach (var b in await db.Bands.Include(b => b.Domains).Include(b => b.Languages).OrderBy(b => b.Id).ToListAsync())
                        Console.WriteLine($"{b.Id,4}  {b.Slug,-20} {b.Name,-30} domains: {string.Join(", ", b.Domains.Select(x => x.HostName))}  languages: {string.Join(", ", b.Languages.Select(x => x.Culture))}");
                    return 0;
                }
            }
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.Globalization.CultureNotFoundException)
        {
            Console.Error.WriteLine($"Error: {ex.Message}");
            return 1;
        }
        return 1;
    }

    private static Dictionary<string, string> ParseOptions(string[] args)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < args.Length; i++)
        {
            if (!args[i].StartsWith("--")) continue;
            var key = args[i][2..];
            result[key] = i + 1 < args.Length && !args[i + 1].StartsWith("--") ? args[++i] : "true";
        }
        return result;
    }

    private static string Required(Dictionary<string, string> options, string key) =>
        options.TryGetValue(key, out var v) && !string.IsNullOrWhiteSpace(v) ? v : throw new ArgumentException($"--{key} is required.");

    private static IEnumerable<string> SplitList(string value) =>
        value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
