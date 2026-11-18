using Microsoft.AspNetCore.Identity;

namespace EnergyMonitor.Api;

/// <summary>
/// User management from the command line (there is no public sign-up):
///   dotnet EnergyMonitor.Api.dll user add &lt;name&gt;      (password read from stdin or HEM_PASSWORD)
///   dotnet EnergyMonitor.Api.dll user passwd &lt;name&gt;
///   dotnet EnergyMonitor.Api.dll user unlock &lt;name&gt;
///   dotnet EnergyMonitor.Api.dll user delete &lt;name&gt;
///   dotnet EnergyMonitor.Api.dll user list
/// </summary>
public static class UserCli
{
    public static async Task<int> RunAsync(string[] args, UserManager<IdentityUser> users)
    {
        var cmd = args.ElementAtOrDefault(0);
        var name = args.ElementAtOrDefault(1);
        if (cmd == "list")
        {
            foreach (var u in users.Users.OrderBy(u => u.UserName)) Console.WriteLine(u.UserName);
            return 0;
        }
        if (cmd is null || name is null)
        {
            Console.Error.WriteLine("usage: user add|passwd|unlock|delete <name> | user list");
            return 2;
        }

        var user = await users.FindByNameAsync(name);
        IdentityResult result;
        switch (cmd)
        {
            case "add":
                if (user is not null) { Console.Error.WriteLine("user already exists"); return 1; }
                result = await users.CreateAsync(new IdentityUser(name), ReadPassword());
                break;
            case "passwd" when user is not null:
                await users.RemovePasswordAsync(user);
                result = await users.AddPasswordAsync(user, ReadPassword());
                if (result.Succeeded) await users.UpdateSecurityStampAsync(user);
                break;
            case "unlock" when user is not null:
                await users.ResetAccessFailedCountAsync(user);
                result = await users.SetLockoutEndDateAsync(user, null);
                break;
            case "delete" when user is not null:
                result = await users.DeleteAsync(user);
                break;
            default:
                Console.Error.WriteLine(user is null ? "user not found" : "unknown command");
                return 1;
        }

        foreach (var e in result.Errors) Console.Error.WriteLine(e.Description);
        Console.WriteLine(result.Succeeded ? "ok" : "failed");
        return result.Succeeded ? 0 : 1;
    }

    private static string ReadPassword()
    {
        var env = Environment.GetEnvironmentVariable("HEM_PASSWORD");
        if (!string.IsNullOrEmpty(env)) return env;
        if (Console.IsInputRedirected) return Console.ReadLine() ?? "";
        Console.Write("Password (min 12 caratteri): ");
        var pw = new System.Text.StringBuilder();
        while (true)
        {
            var k = Console.ReadKey(intercept: true);
            if (k.Key == ConsoleKey.Enter) break;
            if (k.Key == ConsoleKey.Backspace) { if (pw.Length > 0) pw.Length--; }
            else pw.Append(k.KeyChar);
        }
        Console.WriteLine();
        return pw.ToString();
    }
}
