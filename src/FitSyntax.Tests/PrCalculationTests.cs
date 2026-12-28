using System.Collections.ObjectModel;
using FitSyntax.Models;
using FitSyntax.Services;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;

namespace FitSyntax.Tests;

[TestFixture]
public sealed class PrCalculationTests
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

    private static WorkoutHistoryItem MakeHistory(string exerciseName, DateTime date, params (double weight, int reps)[] sets) =>
        new()
        {
            Id = Guid.NewGuid().ToString("N"),
            Date = date,
            DateLabel = date.ToString("ddd, MMM d"),
            Title = "Test Session",
            Exercises =
            [
                new ActiveExercise
                {
                    Name = exerciseName,
                    CategoryLabel = "BACK",
                    Sets = new ObservableCollection<WorkoutSet>(
                        sets.Select((s, idx) => new WorkoutSet
                        {
                            SetNumber = idx + 1,
                            WeightLb = s.weight,
                            WeightUnit = "lbs",
                            Reps = s.reps,
                            State = SetState.Completed
                        }))
                }
            ]
        };

    [Test]
    public void PrPrefersHeaviestWeightOverMoreReps()
    {
        var store = CreateStore();
        store.HistoryItems.Clear();
        store.HistoryItems.Add(MakeHistory("Lat Machine", DateTime.Today.AddDays(-12), (70, 12)));

        var active = new ActiveExercise
        {
            Name = "Lat Machine",
            CategoryLabel = "BACK",
            PrLabel = "PR: 70lb × 12",
            Sets = new ObservableCollection<WorkoutSet>
            {
                new() { SetNumber = 1, WeightLb = 85, WeightUnit = "lbs", Reps = 8, State = SetState.Completed }
            }
        };

        store.RefreshExercisePr(active);

        Assert.That(active.PrLabel, Is.EqualTo("PR: 85lb × 8"));
    }

    [Test]
    public void PrUsesMostRepsAsTieBreakerAtEqualWeight()
    {
        var store = CreateStore();
        store.HistoryItems.Clear();
        store.HistoryItems.Add(MakeHistory("Lat Machine", DateTime.Today.AddDays(-12), (70, 8)));

        var active = new ActiveExercise
        {
            Name = "Lat Machine",
            CategoryLabel = "BACK",
            Sets = new ObservableCollection<WorkoutSet>
            {
                new() { SetNumber = 1, WeightLb = 70, WeightUnit = "lbs", Reps = 12, State = SetState.Completed }
            }
        };

        store.RefreshExercisePr(active);

        Assert.That(active.PrLabel, Is.EqualTo("PR: 70lb × 12"));
    }

    [Test]
    public void PrIgnoresIncompleteAndZeroRepSets()
    {
        var store = CreateStore();
        store.HistoryItems.Clear();
        store.HistoryItems.Add(MakeHistory("Lat Machine", DateTime.Today.AddDays(-12), (70, 12)));

        var active = new ActiveExercise
        {
            Name = "Lat Machine",
            CategoryLabel = "BACK",
            Sets = new ObservableCollection<WorkoutSet>
            {
                new() { SetNumber = 1, WeightLb = 100, WeightUnit = "lbs", Reps = 8, State = SetState.Active },
                new() { SetNumber = 2, WeightLb = 120, WeightUnit = "lbs", Reps = 0, State = SetState.Completed },
                new() { SetNumber = 3, WeightLb = 110, WeightUnit = "lbs", Reps = 5, State = SetState.Upcoming }
            }
        };

        store.RefreshExercisePr(active);

        Assert.That(active.PrLabel, Is.EqualTo("PR: 70lb × 12"));
    }

    [Test]
    public void RefreshExercisePrRaisesPropertyChangedOnActiveAndCatalog()
    {
        var store = CreateStore();
        store.HistoryItems.Clear();
        store.HistoryItems.Add(MakeHistory("Lat Machine", DateTime.Today.AddDays(-12), (70, 12)));

        var catalog = store.FindCatalogExercise("Lat Machine");
        Assert.That(catalog, Is.Not.Null);

        var activeProps = new List<string?>();
        var catalogProps = new List<string?>();

        var active = new ActiveExercise
        {
            Name = "Lat Machine",
            CategoryLabel = "BACK",
            PrLabel = "PR: 70lb × 12",
            Sets = new ObservableCollection<WorkoutSet>
            {
                new() { SetNumber = 1, WeightLb = 85, WeightUnit = "lbs", Reps = 8, State = SetState.Completed }
            }
        };

        active.PropertyChanged += (_, e) => activeProps.Add(e.PropertyName);
        catalog!.PropertyChanged += (_, e) => catalogProps.Add(e.PropertyName);

        store.RefreshExercisePr(active);

        Assert.That(active.PrLabel, Is.EqualTo("PR: 85lb × 8"));
        Assert.That(activeProps, Does.Contain(nameof(ActiveExercise.PrLabel)));
        Assert.That(catalog.PrLabel, Is.EqualTo("PR: 85lb × 8"));
        Assert.That(catalog.DisplayPrLabel, Is.EqualTo("PR: 85lb × 8"));
        Assert.That(catalogProps, Does.Contain(nameof(ExerciseCatalogItem.PrLabel)));
        Assert.That(catalogProps, Does.Contain(nameof(ExerciseCatalogItem.DisplayPrLabel)));
    }

    [Test]
    public void ReloadingFromDiskRecomputesStalePrLabels()
    {
        var store = CreateStore();
        store.HistoryItems.Clear();
        store.HistoryItems.Add(MakeHistory("Lat Machine", DateTime.Today.AddDays(-12), (70, 12)));

        store.ActiveExercises.Clear();
        store.ActiveExercises.Add(new ActiveExercise
        {
            Name = "Lat Machine",
            CategoryLabel = "BACK",
            PrLabel = "PR: 70lb × 12", // intentionally stale
            Sets = new ObservableCollection<WorkoutSet>
            {
                new() { SetNumber = 1, WeightLb = 85, WeightUnit = "lbs", Reps = 8, State = SetState.Completed }
            }
        });

        var catalog = store.FindCatalogExercise("Lat Machine");
        Assert.That(catalog, Is.Not.Null);
        catalog!.PrLabel = "PR: 70lb × 12"; // intentionally stale

        store.SaveLocalImmediate();

        // Reload into a brand-new WorkoutStore instance from the same disk directory
        var reloaded = CreateStore();

        var reloadedActive = reloaded.ActiveExercises.First(e => e.Name == "Lat Machine");
        var reloadedCatalog = reloaded.FindCatalogExercise("Lat Machine");

        Assert.That(reloadedActive.PrLabel, Is.EqualTo("PR: 85lb × 8"));
        Assert.That(reloadedCatalog, Is.Not.Null);
        Assert.That(reloadedCatalog!.PrLabel, Is.EqualTo("PR: 85lb × 8"));
    }

    [Test]
    public void EditingOrDeletingHistoryWorkoutRecomputesPrLabels()
    {
        var store = CreateStore();
        store.HistoryItems.Clear();
        var oldSession = MakeHistory("Lat Machine", DateTime.Today.AddDays(-12), (70, 12));
        var prSession = MakeHistory("Lat Machine", DateTime.Today.AddDays(-2), (95, 6));
        store.HistoryItems.Add(prSession);
        store.HistoryItems.Add(oldSession);

        store.SaveHistoryWorkoutChanges(prSession.Id);
        Assert.That(store.FindCatalogExercise("Lat Machine")!.PrLabel, Is.EqualTo("PR: 95lb × 6"));

        // Now delete the 95lb session — PR should drop back to 70lb × 12
        store.DeleteHistoryWorkout(prSession.Id);
        Assert.That(store.FindCatalogExercise("Lat Machine")!.PrLabel, Is.EqualTo("PR: 70lb × 12"));
    }
}
