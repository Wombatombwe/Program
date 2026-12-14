namespace ConfigMind.Application.Diagnostics;

public interface IDiagnosticsService
{
    DiagnosticsSnapshot GetSnapshot();
}
