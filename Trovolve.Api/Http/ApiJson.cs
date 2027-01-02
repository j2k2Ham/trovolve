using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Trovolve.Api.Http;

/// <summary>
/// How the endpoints read and write JSON: from code the compiler writes for each type sent or received, not by
/// reflection, so that a phone's trimmed app can never drop a part of one a page asks for.
/// </summary>
internal static class ApiJson
{
    /// <summary>What the page sends, its property names in any case.</summary>
    public static JsonSerializerOptions Reading { get; } = new() { PropertyNameCaseInsensitive = true, TypeInfoResolver = ApiJsonTypes.Default };

    /// <summary>What is sent back, property names as declared, as they always have been: the page reads them that way.</summary>
    public static JsonSerializerOptions Writing { get; } = new() { TypeInfoResolver = ApiJsonTypes.Default };

    /// <summary>
    /// How <paramref name="value"/> is written: as what it is rather than as what it was declared, so that a value given
    /// as a base type keeps its own fields; nothing, as what it was declared.
    /// </summary>
    public static JsonTypeInfo For<T>(T value) => Writing.GetTypeInfo(value is null ? typeof(T) : value.GetType());
}

/// <summary>An answer saying what was wrong.</summary>
/// <param name="Error">What was wrong, and what to do.</param>
internal sealed record ErrorAnswer([property: JsonPropertyName("error")] string Error);

/// <summary>A scan started.</summary>
/// <param name="InstanceId">The scan, by which its progress is asked.</param>
internal sealed record ScanStartedAnswer([property: JsonPropertyName("instanceId")] string InstanceId);

/// <summary>The pictures that wait being read, or what they still need.</summary>
/// <param name="InstanceId">The reading, by which its progress is asked and it is stopped, as a scan's; none when it did not start.</param>
/// <param name="Needs">What has to be there first, as <see cref="WaitingPictures"/> says it; none when it started.</param>
internal sealed record ReadingWaitingAnswer([property: JsonPropertyName("instanceId")] string? InstanceId, [property: JsonPropertyName("needs")] string? Needs);

/// <summary>A scan's results cleared.</summary>
/// <param name="Forgotten">How many files' records were forgotten.</param>
internal sealed record ScanClearedAnswer([property: JsonPropertyName("forgotten")] int Forgotten);

/// <summary>A line of the scan's log, as the page reads it.</summary>
/// <param name="InstanceId">The scan it is about.</param>
/// <param name="Timestamp">When it was written.</param>
/// <param name="Level">How much it matters.</param>
/// <param name="Message">What it says.</param>
internal sealed record ScanLogItem(
    [property: JsonPropertyName("instanceId")] string InstanceId,
    [property: JsonPropertyName("timestamp")] DateTime Timestamp,
    [property: JsonPropertyName("level")] string Level,
    [property: JsonPropertyName("message")] string Message);

/// <summary>The scan's log lines given out since last asked.</summary>
/// <param name="Items">The lines.</param>
/// <param name="Count">How many there are.</param>
internal sealed record ScanLogAnswer([property: JsonPropertyName("items")] IReadOnlyList<ScanLogItem> Items, [property: JsonPropertyName("count")] int Count);

/// <summary>How the service stands.</summary>
/// <param name="Status">"ok" while it answers.</param>
/// <param name="StoragePrimaryConfigured">Whether a folder to scan is set.</param>
/// <param name="StorageSecondaryConfigured">Whether a second folder is set.</param>
internal sealed record HealthAnswer(
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("storagePrimaryConfigured")] bool StoragePrimaryConfigured,
    [property: JsonPropertyName("storageSecondaryConfigured")] bool StorageSecondaryConfigured);

/// <summary>How far a scan has got.</summary>
/// <param name="InstanceId">The scan.</param>
/// <param name="StartedUtc">When it started.</param>
/// <param name="CompletedUtc">When it finished; none while it runs.</param>
/// <param name="PrimaryTotal">Files in the folder scanned.</param>
/// <param name="PrimaryProcessed">Of those, how many have been gone through.</param>
/// <param name="PrimaryPercent">How far through the folder it is.</param>
/// <param name="SecondaryTotal">Files in the second folder.</param>
/// <param name="SecondaryProcessed">Of those, how many have been gone through.</param>
/// <param name="SecondaryPercent">How far through the second folder it is.</param>
/// <param name="OverallPercent">How far through both it is.</param>
/// <param name="SecondsLeft">Seconds left; none until there is something to go by.</param>
/// <param name="Recent">The latest pictures read that have a preview, oldest first.</param>
/// <param name="PicturesRead">How many pictures it has gone through that have a preview; where it reads only those that waited, how many of them it has read.</param>
internal sealed record ScanProgressAnswer(
    [property: JsonPropertyName("instanceId")] string InstanceId,
    [property: JsonPropertyName("startedUtc")] DateTime StartedUtc,
    [property: JsonPropertyName("completedUtc")] DateTime? CompletedUtc,
    [property: JsonPropertyName("primaryTotal")] int PrimaryTotal,
    [property: JsonPropertyName("primaryProcessed")] int PrimaryProcessed,
    [property: JsonPropertyName("primaryPercent")] double PrimaryPercent,
    [property: JsonPropertyName("secondaryTotal")] int SecondaryTotal,
    [property: JsonPropertyName("secondaryProcessed")] int SecondaryProcessed,
    [property: JsonPropertyName("secondaryPercent")] double SecondaryPercent,
    [property: JsonPropertyName("overallPercent")] double OverallPercent,
    [property: JsonPropertyName("secondsLeft")] double? SecondsLeft,
    [property: JsonPropertyName("recent")] IReadOnlyList<string> Recent,
    [property: JsonPropertyName("picturesRead")] int PicturesRead);

/// <summary>How far the latest scan has got, and how many files are on record.</summary>
/// <param name="InstanceId">The scan.</param>
/// <param name="Started">When it started.</param>
/// <param name="Completed">When it finished; none while it runs.</param>
/// <param name="PrimaryTotal">Files in the folder scanned.</param>
/// <param name="PrimaryProcessed">Of those, how many have been gone through.</param>
/// <param name="PrimaryPercent">How far through the folder it is.</param>
/// <param name="SecondaryTotal">Files in the second folder.</param>
/// <param name="SecondaryProcessed">Of those, how many have been gone through.</param>
/// <param name="SecondaryPercent">How far through the second folder it is.</param>
/// <param name="OverallPercent">How far through both it is.</param>
/// <param name="TotalPhotos">Files on record from every scan so far.</param>
/// <param name="PicturesToReadAgain">Pictures among them whose record is out of date, which the next scan reads again.</param>
/// <param name="VideosToReadAgain">Videos among them whose record is out of date.</param>
/// <param name="ReadsAs">How pictures are read now, which changes whenever records go out of date.</param>
/// <param name="Waiting">The pictures this device could not read, by why; none when there are none.</param>
/// <param name="OnlyWaiting">Whether that scan reads, or read, only the pictures that waited.</param>
internal sealed record ScanStatusAnswer(
    [property: JsonPropertyName("instanceId")] string InstanceId,
    [property: JsonPropertyName("started")] DateTime Started,
    [property: JsonPropertyName("completed")] DateTime? Completed,
    [property: JsonPropertyName("primaryTotal")] int PrimaryTotal,
    [property: JsonPropertyName("primaryProcessed")] int PrimaryProcessed,
    [property: JsonPropertyName("primaryPercent")] double PrimaryPercent,
    [property: JsonPropertyName("secondaryTotal")] int SecondaryTotal,
    [property: JsonPropertyName("secondaryProcessed")] int SecondaryProcessed,
    [property: JsonPropertyName("secondaryPercent")] double SecondaryPercent,
    [property: JsonPropertyName("overallPercent")] double OverallPercent,
    [property: JsonPropertyName("totalPhotos")] int TotalPhotos,
    [property: JsonPropertyName("picturesToReadAgain")] int PicturesToReadAgain,
    [property: JsonPropertyName("videosToReadAgain")] int VideosToReadAgain,
    [property: JsonPropertyName("readsAs")] string ReadsAs,
    [property: JsonPropertyName("waiting")] IReadOnlyList<WaitingPictures> Waiting,
    [property: JsonPropertyName("onlyWaiting")] bool OnlyWaiting);

/// <summary>The pictures that wait for one reason.</summary>
/// <param name="Reason">Why: "hevc" for a HEIC where there was no HEVC decoder; for good on a phone, "camera" for a HEIF photo saved as cameras save them, "hdr" for an HDR one and "tiff".</param>
/// <param name="Count">How many.</param>
/// <param name="Needs">What the person has to add first: "hevcVideoExtensions" or "mediaFeaturePack", or "trovolveOpenedAgain" when only that is left; none once they can be read, and none where nothing can be added.</param>
internal sealed record WaitingPictures(
    [property: JsonPropertyName("reason")] string Reason,
    [property: JsonPropertyName("count")] int Count,
    [property: JsonPropertyName("needs")] string? Needs);

/// <summary>A file removed.</summary>
/// <param name="HeldAt">Where it waits now.</param>
/// <param name="Companions">How many files went with it.</param>
/// <param name="BatchId">The change that moved it, for Undo; none when nothing was written down.</param>
internal sealed record RemovedAnswer(
    [property: JsonPropertyName("heldAt")] string? HeldAt,
    [property: JsonPropertyName("companions")] int Companions,
    [property: JsonPropertyName("batchId")] string? BatchId);

/// <summary>Every type the endpoints read or write, for which the compiler writes the JSON code.</summary>
[JsonSerializable(typeof(Trovolve.Contracts.About.AboutDto))]
[JsonSerializable(typeof(Trovolve.Contracts.About.TimingsDto))]
[JsonSerializable(typeof(Trovolve.Contracts.About.MapDetailDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Accounts.AccountDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Accounts.AccountRoomRequest))]
[JsonSerializable(typeof(Trovolve.Contracts.Accounts.AccountCodeRequest))]
[JsonSerializable(typeof(Trovolve.Contracts.Accounts.AccountSignInRequest))]
[JsonSerializable(typeof(Trovolve.Contracts.Accounts.AccountPasswordRequest))]
[JsonSerializable(typeof(Trovolve.Contracts.Accounts.AccountNewPasswordRequest))]
[JsonSerializable(typeof(Trovolve.Contracts.Accounts.AccountBrowserRequest))]
[JsonSerializable(typeof(Trovolve.Contracts.Accounts.AccountBrowserDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Accounts.AccountSignedOutDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Accounts.AccountDeviceDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Accounts.AccountDeletedDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Accounts.AccountDevicesDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Transfer.BackupSettingsDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Transfer.BackupTileDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Transfer.BackupStateDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Transfer.LibraryBackupDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Transfer.ItemCountDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Transfer.SafeReviewDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Transfer.ArrivingBackupDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Transfer.BackupEventDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Transfer.BackupPhoneDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Transfer.BackupStartRequest))]
[JsonSerializable(typeof(Trovolve.Contracts.Transfer.SafeRemoveRequest))]
[JsonSerializable(typeof(Trovolve.Contracts.Transfer.SafeRemovalDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Transfer.BackupFolderRequest))]
[JsonSerializable(typeof(Trovolve.Contracts.Transfer.ForgottenComputerDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Transfer.BackupPauseRequest))]
[JsonSerializable(typeof(Trovolve.Contracts.Cleaning.CategorySummaryDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Cleaning.CategoryReportDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Cleaning.BurstDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Cleaning.CategoryDeleteRequest))]
[JsonSerializable(typeof(Trovolve.Contracts.Cleaning.CategoryRemovalDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Cleaning.CompressionEstimatesDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Cleaning.CompressibleVideoDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Cleaning.CompressedVideoDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Cleaning.CompressionStateDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Cleaning.CompressStartRequest))]
[JsonSerializable(typeof(Trovolve.Contracts.Cleaning.NoticeStateDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Cleaning.NoticeChangeRequest))]
[JsonSerializable(typeof(Trovolve.Contracts.Cleaning.NoticeOpenedDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Duplicates.PhotoItemDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Duplicates.GroupMemberDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Duplicates.DuplicateGroupDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Duplicates.DuplicateGroupsPageDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Duplicates.RemoveGroupsRequest))]
[JsonSerializable(typeof(Trovolve.Contracts.Duplicates.BulkRemovalResultDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Duplicates.FindingsDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Duplicates.FindingDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.FixGroupDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.ComputerNamesDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.FixesDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.FixDatesRequest))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.FixKindRequest))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.FixResultDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.RenamingDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.RenamedFileDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Folders.FolderDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Folders.FolderListingDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Library.PhotoAccessDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.LocationDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.LocationProgressDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.SendResultDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.LocationActivityDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.LocationsDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.LocationSpaceDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.LocationDetailsDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.ServerConnectionDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.LocationIdDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.LocationNameDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.CountAtDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.SendToDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.OrganizePlaceDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.OrganizeFileDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.OrganizeFilesDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.OrganizeProgressDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.OrganizeRequestFile))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.OrganizeRemoveRequest))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.OrganizeRequest))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.OrganizeExistingDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.OrganizeClashDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.OrganizePlanItemDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.OrganizePlanDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.OrganizeMovedDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.OrganizeApplyDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.OrganizeBatchDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.OrganizeUndoDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Transfer.PairingStateDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Transfer.ComputerNameRequest))]
[JsonSerializable(typeof(Trovolve.Contracts.Transfer.PairingCodeRequest))]
[JsonSerializable(typeof(Trovolve.Contracts.Transfer.PairingAccountRequest))]
[JsonSerializable(typeof(Trovolve.Contracts.Plans.PlanDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Plans.PlanOfferDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Plans.PlanTestRequest))]
[JsonSerializable(typeof(Trovolve.Contracts.Plans.PlanBuyRequest))]
[JsonSerializable(typeof(Trovolve.Contracts.Plans.PlanBuyResultDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Plans.TermsDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Removed.RemovedFolderDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Removed.RemovedFilesDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Removed.EraseRemovedRequest))]
[JsonSerializable(typeof(Trovolve.Contracts.Removed.EraseRemovedDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Cleaning.SearchPartDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Cleaning.SearchResultDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Cleaning.PhotoDetailsDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Cleaning.FavoriteRequest))]
[JsonSerializable(typeof(Trovolve.Contracts.Cleaning.PlayRequest))]
[JsonSerializable(typeof(Trovolve.Contracts.Cleaning.SharePhotoRequest))]
[JsonSerializable(typeof(Trovolve.Contracts.Organizing.SwipeCardDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organizing.SwipeDayDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organizing.SwipeFreedDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organizing.SwipeStateDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organizing.SwipeDecideRequest))]
[JsonSerializable(typeof(Trovolve.Contracts.Organizing.SwipeSpareRequest))]
[JsonSerializable(typeof(Trovolve.Contracts.Organizing.SwipeDeleteRequest))]
[JsonSerializable(typeof(Trovolve.Contracts.Transfer.SendStartRequest))]
[JsonSerializable(typeof(Trovolve.Contracts.Transfer.TransferConfirmRequest))]
[JsonSerializable(typeof(Trovolve.Contracts.Transfer.SendStateDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Transfer.DeleteSentDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Transfer.FoundPhoneDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Transfer.FoundPhonesDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Transfer.ReceiveStartRequest))]
[JsonSerializable(typeof(Trovolve.Contracts.Transfer.ReceiveStateDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.TownDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.TripDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.TripFolderDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.TripsDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.TripDayDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.TripDetailDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.TripNameRequest))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.HomeRequest))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.AwayRequest))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.VaultItemDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.VaultRestoreDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.VaultDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.RecoveryKeyDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.VaultIdsRequest))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.VaultUnlockDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Organize.VaultOffDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Cleaning.YearPlaceDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Cleaning.YearTripDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Cleaning.YearReviewDto))]
[JsonSerializable(typeof(Trovolve.Contracts.Cleaning.ShareRequest))]
[JsonSerializable(typeof(ErrorAnswer))]
[JsonSerializable(typeof(ScanStartedAnswer))]
[JsonSerializable(typeof(ReadingWaitingAnswer))]
[JsonSerializable(typeof(ScanClearedAnswer))]
[JsonSerializable(typeof(ScanLogAnswer))]
[JsonSerializable(typeof(HealthAnswer))]
[JsonSerializable(typeof(RemovedAnswer))]
[JsonSerializable(typeof(ScanProgressAnswer))]
[JsonSerializable(typeof(ScanStatusAnswer))]
[JsonSerializable(typeof(List<Trovolve.Contracts.Transfer.BackupPhoneDto>))]
[JsonSerializable(typeof(List<Trovolve.Contracts.Organize.OrganizeBatchDto>))]
[JsonSerializable(typeof(List<Trovolve.Contracts.Duplicates.PhotoItemDto>))]
[JsonSerializable(typeof(List<Trovolve.Contracts.Cleaning.BurstDto>))]
[JsonSerializable(typeof(List<Trovolve.Contracts.Cleaning.CompressibleVideoDto>))]
[JsonSerializable(typeof(List<Trovolve.Contracts.Organize.TownDto>))]
internal sealed partial class ApiJsonTypes : JsonSerializerContext;
