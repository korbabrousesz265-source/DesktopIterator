#nullable enable
using System;
using System.Collections.Generic;

namespace FsrsSharp.Models
{

public sealed class ReviewResult
{
    public ReviewResult(Card card, ReviewLog reviewLog)
    {
        Card = card;
        ReviewLog = reviewLog;
    }

    public Card Card { get; }
    public ReviewLog ReviewLog { get; }
}
}
