using com.steleaf.ventanas.web.Models;
using System.Text.Json.Serialization;

[JsonSerializable(typeof(List<WindowInfo>))]
[JsonSerializable(typeof(WindowInfo))]
public partial class VentanasJsonContext : JsonSerializerContext
{
}
