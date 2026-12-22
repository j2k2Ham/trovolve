using System.Text.Json.Serialization;
using Trovolve.Domain.Services;

namespace Trovolve.iOS;

/// <summary>
/// What the app writes as JSON itself, written by code the compiler writes rather than by reflection, which trimming the
/// app could break: what the widgets show, and a location's secrets in the Keychain.
/// </summary>
[JsonSerializable(typeof(WidgetSnapshot))]
[JsonSerializable(typeof(Dictionary<string, string>))]
internal sealed partial class IosJson : JsonSerializerContext;
