using System.Collections.ObjectModel;
using FitSyntax.Models;
using FitSyntax.Services;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;

namespace FitSyntax.Tests;

[TestFixture]
public sealed class WorkoutStoreTests
{
    private string _tempDir = string.Empty;

    [SetUp]
    public void SetUp()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "fitsyntax-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }

    private WorkoutStore CreateStore() => new(NullLogger<WorkoutStore>.Instance, _tempDir);

    [Test]
    public void ExportAndImportBackupRoundTripsHistoryAndRecomputesPr()
    {
        var store = CreateStore();
        store.HistoryItems.Clear();
        store.HistoryItems.Add(new WorkoutHistoryItem
        {
            Id = "h1",
            Date = DateTime.Today.AddDays(-1),
            DateLabel = DateTime.Today.AddDays(-1).ToString("ddd, MMM d"),
            Title = "Back & Biceps",
            Exercises =
            [
                new ActiveExercise
                {
                    Name = "Lat Machine",
                    CategoryLabel = "BACK",
                    Sets = new ObservableCollection<WorkoutSet>
                    {
                        new() { SetNumber = 1, WeightLb = 90, WeightUnit = "lbs", Reps = 10, State = SetState.Completed }
                    }
                }
            ]
        });

        var json = store.ExportBackupJson();

        var freshDir = Path.Combine(_tempDir, "import-target");
        Directory.CreateDirectory(freshDir);
        var target = new WorkoutStore(NullLogger<WorkoutStore>.Instance, freshDir);

        var ok = target.TryImportBackupJson(json, out var error);

        Assert.That(ok, Is.True, error);
        Assert.That(target.FindCatalogExercise("Lat Machine")!.PrLabel, Is.EqualTo("PR: 90lb × 10"));
    }

    [Test]
    public void BodyweightPrUsesHighestReps()
    {
        var store = CreateStore();
        store.HistoryItems.Clear();
        store.HistoryItems.Add(new WorkoutHistoryItem
        {
            Id = "bw1",
            Date = DateTime.Today.AddDays(-3),
            DateLabel = DateTime.Today.AddDays(-3).ToString("ddd, MMM d"),
            Title = "Bodyweight",
            Exercises =
            [
                new ActiveExercise
                {
                    Name = "Pull-Up",
                    CategoryLabel = "BACK",
                    Sets = new ObservableCollection<WorkoutSet>
                    {
                        new() { SetNumber = 1, WeightLb = 0, WeightUnit = "lbs", Reps = 10, State = SetState.Completed },
                        new() { SetNumber = 2, WeightLb = 0, WeightUnit = "lbs", Reps = 15, State = SetState.Completed }
                    }
                }
            ]
        });

        var active = new ActiveExercise { Name = "Pull-Up", CategoryLabel = "BACK" };
        store.RefreshExercisePr(active);

        Assert.That(active.PrLabel, Is.EqualTo("PR: BW × 15"));
    }
}
