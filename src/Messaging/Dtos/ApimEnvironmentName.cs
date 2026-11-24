using System.Text.Json.Serialization;

namespace Messaging.Dtos;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ApimEnvironmentName
{
  DEV,
  QA,
  PROD,
  SB
}
