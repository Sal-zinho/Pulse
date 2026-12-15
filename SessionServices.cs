namespace Pulso;

internal static partial class WindowsOps
{
    public static readonly string[] OptionalSessionServices = ["Fax", "MapsBroker", "RetailDemo"];

    public static Change PauseService(string service) => new("session-service", service, "", "Stopped", "session-service", true);

    static string SessionServiceQuery(Change change)
    {
        if (!OptionalSessionServices.Contains(change.Name, StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException("Serviço fora da lista de sessões do Pulse.");
        return "$s=Get-Service -Name " + Quote(change.Name) + " -ErrorAction SilentlyContinue;";
    }

    static Saved ReadSessionService(Change change)
    {
        string state = PowerShell(SessionServiceQuery(change) +
            "if($s -and $s.Status -eq 'Running' -and $s.CanStop -and -not ($s.DependentServices|Where-Object Status -ne 'Stopped')){'Running'}" +
            "elseif($s -and $s.Status -eq 'Stopped'){'Stopped'}");
        return state is "Running" or "Stopped" ? new(change, state, change.Kind) : new(change, null, "unavailable");
    }

    static void WriteSessionService(Change change, string? state)
    {
        string action = state switch
        {
            "Stopped" => "if(-not $s.CanStop -or ($s.DependentServices|Where-Object Status -ne 'Stopped')){throw 'Service is busy or has active dependents.'};Stop-Service -InputObject $s",
            "Running" => "$s.Start()",
            _ => throw new InvalidOperationException("Estado do serviço inválido.")
        };
        PowerShell(SessionServiceQuery(change) + "if(-not $s){throw 'Service unavailable.'};" +
            $"if($s.Status -ne '{state}'){{{action};$s.WaitForStatus('{state}',[TimeSpan]::FromSeconds(8))}}", 17000);
    }
}
