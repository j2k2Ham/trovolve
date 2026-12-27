using System.Text.Json.Serialization;
using Trovolve.Domain.Services;

namespace Trovolve.iOS;

/// <summary>
/// What the app writes as JSON itself, written by code the compiler writes rather than by reflection, which trimming the
/// app could break: what the widgets show. A location's secrets are written by <c>LocationSecretsFormat</c>, as on Android.
/// </summary>
[JsonSerializable(typeof(WidgetSnapshot))]
internal sealed partial class IosJson : JsonSerializerContext;
