using System.Text.Json.Serialization;
using Trovolve.Domain.Services;

namespace Trovolve.iOS;

/// <summary>
/// What the app writes as JSON itself, written by code the compiler writes rather than by reflection, which trimming the
/// app could break: what the widgets show, and what it reads for the lasting check of the decoders. A location's secrets are written by <c>LocationSecretsFormat</c>, as on Android.
/// </summary>
[JsonSerializable(typeof(WidgetSnapshot))]
[JsonSerializable(typeof(StandInReading))]
internal sealed partial class IosJson : JsonSerializerContext;
