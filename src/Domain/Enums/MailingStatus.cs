namespace Domain.Enums;

/// <summary>Lifecycle of a mailing.</summary>
public enum MailingStatus
{
    /// <summary>Being written; can be edited and deleted.</summary>
    Draft = 0,

    /// <summary>Recipients are fixed and the background job is sending.</summary>
    Sending = 1,

    /// <summary>Sending is on hold; resuming continues where it stopped.</summary>
    Paused = 2,

    /// <summary>Every recipient has been processed.</summary>
    Completed = 3,

    /// <summary>Stopped for good; recipients not yet sent are skipped.</summary>
    Cancelled = 4
}
