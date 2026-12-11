#nullable enable
using System;
using System.Collections.Generic;

namespace FsrsSharp.Models
{

public sealed class ReviewLog
{
    public ReviewLog(Guid cardId, Rating rating, DateTimeOffset reviewDatetime, long? reviewDuration)
    {
        CardId = cardId;
        Rating = rating;
        ReviewDatetime = reviewDatetime;
        ReviewDuration = reviewDuration;
    }

    /// <summary>
    /// The id of the card being reviewed.
    /// </summary>
    public Guid CardId { get; private set; }

    /// <summary>
    /// The rating given to the card during the review.
    /// </summary>
    public Rating Rating { get; private set; }

    /// <summary>
    /// The date and time of the review.
    /// </summary>
    public DateTimeOffset ReviewDatetime { get; private set; }

    /// <summary>
    /// The number of milliseconds it took to review the card or None if unspecified.
    /// </summary>
    public long? ReviewDuration { get; private set; }
}
}
