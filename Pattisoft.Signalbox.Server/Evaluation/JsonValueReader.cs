using System.Text.Json;

namespace Pattisoft.Signalbox.Server.Evaluation;

/// <summary>Reads a served JSON value as the type the caller asked for; false when it has another type.</summary>
internal delegate bool JsonValueReader<T>(JsonElement json, out T value);
