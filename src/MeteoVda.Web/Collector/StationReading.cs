namespace MeteoVda.Web.Collector;

/// <summary>What became of a request to read one station now.</summary>
public enum StationReading
{
    Read,

    /// <summary>Read less than an hour ago: the source has nothing new, and was not asked.</summary>
    AlreadyRead,

    /// <summary>Not in the list of the source, or not any more.</summary>
    Unknown,

    /// <summary>Not read by the collection yet: its first reading is a whole year.</summary>
    NotCollected,

    /// <summary>The collection, or another request, is asking the source.</summary>
    Busy,

    /// <summary>The source refuses, or did less than half an hour ago.</summary>
    Refused,

    /// <summary>The source answered, but not in the form expected.</summary>
    Unreadable,

    /// <summary>Asked for too often in the last hour.</summary>
    TooMany,
}
