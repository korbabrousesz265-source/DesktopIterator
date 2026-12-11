#nullable enable
using System;
using System.Collections.Generic;

namespace FsrsSharp.Configuration
{

public class FsrsConfig
{
    public double DesiredRetention { get; set; } = 0.9;
    public int MaximumInterval { get; set; } = 36500;
    public bool EnableFuzzing { get; set; } = true;
    public TimeSpan[] LearningSteps { get; set; } = new[] { TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(10) };
    public TimeSpan[] RelearningSteps { get; set; } = new[] { TimeSpan.FromMinutes(10) };

    public FsrsParameters Parameters { get; set; } = new();
}
}
