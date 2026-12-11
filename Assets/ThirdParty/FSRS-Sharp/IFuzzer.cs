#nullable enable
using System;
using System.Collections.Generic;

namespace FsrsSharp
{

public interface IFuzzer
{
    TimeSpan ApplyFuzz(TimeSpan interval, int maxInterval);
}
}
