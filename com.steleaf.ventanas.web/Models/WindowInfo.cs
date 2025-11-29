namespace com.steleaf.ventanas.web.Models
{
    public sealed record WindowInfo(
        long Handle,
        int ProcessId,
        string ProcessName,
        string Title,
        string? IconPngBase64);
}
