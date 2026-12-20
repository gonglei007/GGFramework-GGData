using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using GGFramework.Core.Persistence.Tests;
public sealed class FileStorageTests
{
    [TestCaseSource(nameof(Cases))]
    public void Contract(string scenario)
    {
        string root = Path.Combine(Path.GetTempPath(), "GGFrameworkFileStorage-" + Guid.NewGuid().ToString("N"));
        try
        {
            FileStorageScenarios.Cases(root)[scenario]();
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }

    public static IEnumerable<TestCaseData> Cases()
    {
        foreach (string scenario in FileStorageScenarios.Cases(Path.GetTempPath()).Keys)
            yield return new TestCaseData(scenario).SetName(scenario);
    }
}
