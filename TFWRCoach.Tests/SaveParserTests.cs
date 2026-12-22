using System;
using System.IO;
using System.Linq;
using TFWRCoach.Core.Save;
using Xunit;

namespace TFWRCoach.Tests;

public sealed class SaveParserTests
{
    private readonly SaveParser _parser = new();

    [Fact]
    public void ParsesInventoryUnlocksWorldAndDrone()
    {
        const string json = """
        {
          "version": "1.0",
          "worldSize": 5,
          "player": { "x": 2, "y": 3 },
          "inventory": {
            "Items.Hay": 12,
            "Wood": { "amount": 4 },
            "Carrot": "7"
          },
          "unlocks": {
            "Unlocks.Loops": 1,
            "Plant": true,
            "Senses": false
          },
          "tiles": [
            { "x": 0, "y": 0, "ground": "Grassland", "entity": "Grass", "growth": 0.5 }
          ]
        }
        """;

        var snapshot = _parser.Parse(json, "/tmp/save.json", "FarmOne");

        Assert.Equal("1.0", snapshot.SaveVersion);
        Assert.Equal(5, snapshot.WorldSize);
        Assert.Equal(2, snapshot.DroneX);
        Assert.Equal(3, snapshot.DroneY);
        Assert.Equal(12, snapshot.Item("Hay"));
        Assert.Equal(4, snapshot.Item("Wood"));
        Assert.Equal(7, snapshot.Item("Carrot"));
        Assert.Equal(1, snapshot.Unlock("Loops"));
        Assert.Equal(1, snapshot.Unlock("Plant"));
        Assert.Equal(0, snapshot.Unlock("Senses"));
        Assert.Single(snapshot.Tiles);
        Assert.Equal("Grass", snapshot.Tiles[0].Entity);
        Assert.False(snapshot.IsPartial);
    }

    [Fact]
    public void MissingFieldsReturnPartialSnapshotWithWarnings()
    {
        var snapshot = _parser.Parse("""{"version":"1.0"}""", "/tmp/save.json", "Empty");

        Assert.True(snapshot.IsPartial);
        Assert.Contains(snapshot.Warnings, w => w.Contains("inventory", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(snapshot.Warnings, w => w.Contains("unlock", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(0, snapshot.Item("Hay"));
        Assert.Equal(0, snapshot.Unlock("Loops"));
    }

    [Fact]
    public void InvalidJsonReturnsPartialSnapshot()
    {
        var snapshot = _parser.Parse("{not json", "/tmp/save.json", "Bad");

        Assert.True(snapshot.IsPartial);
        Assert.NotNull(snapshot.ParseError);
        Assert.Contains(snapshot.Warnings, w => w.Contains("not valid JSON", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void ParsesListInventoryAndDeepNestedUnlocks()
    {
        const string json = """
        {
          "save": {
            "player": {
              "inventory": [
                { "name": "Hay", "amount": 9 },
                { "name": "Items.Wood", "count": 3 }
              ]
            },
            "progress": {
              "unlocks": [
                "Loops",
                { "name": "Plant", "level": 2 }
              ]
            }
          }
        }
        """;

        var snapshot = _parser.Parse(json, "/tmp/save.json", "Nested");

        Assert.True(snapshot.InventoryRecognized);
        Assert.True(snapshot.UnlocksRecognized);
        Assert.Equal(9, snapshot.Item("Hay"));
        Assert.Equal(3, snapshot.Item("Wood"));
        Assert.Equal(1, snapshot.Unlock("Loops"));
        Assert.Equal(2, snapshot.Unlock("Plant"));
    }

    [Fact]
    public void ParsesRealSerializeListAndSuffixUnlockLevels()
    {
        const string json = """
        {
          "items": {
            "serializeList": [
              { "name": "hay", "nr": 70810.0 },
              { "name": "wood", "nr": 31537.0 }
            ]
          },
          "unlocks": ["grass_5", "loops", "carrots_4", "speed_5"],
          "version": 3
        }
        """;

        var snapshot = _parser.Parse(json, "/tmp/save.json", "Save0");

        Assert.True(snapshot.InventoryRecognized);
        Assert.True(snapshot.UnlocksRecognized);
        Assert.Equal(70810, snapshot.Item("Hay"));
        Assert.Equal(31537, snapshot.Item("Wood"));
        Assert.Equal(5, snapshot.Unlock("grass"));
        Assert.Equal(1, snapshot.Unlock("Loops"));
        Assert.Equal(4, snapshot.Unlock("Carrots"));
        Assert.Equal(5, snapshot.Unlock("Speed"));
        Assert.False(snapshot.IsPartial);
    }

    [Fact]
    public void UnlockListKeepsHighestLevelForDuplicateName()
    {
        var snapshot = _parser.Parse("""
        { "unlocks": ["carrots_4", "carrots"], "items": { "serializeList": [] } }
        """, "/tmp/save.json", "Save0");

        Assert.Equal(4, snapshot.Unlock("Carrots"));
    }

    [Fact]
    public void ParsesRealSchemaFixture()
    {
        var fixture = Path.Combine(AppContext.BaseDirectory, "fixtures", "save-real-schema.json");
        var snapshot = _parser.ParseFile(fixture);

        Assert.True(snapshot.InventoryRecognized);
        Assert.True(snapshot.UnlocksRecognized);
        Assert.Equal(70810, snapshot.Item("Hay"));
        Assert.Equal(4, snapshot.Unlock("Carrots"));
        Assert.Equal(5, snapshot.Unlock("Speed"));
        Assert.Equal(1, snapshot.Unlock("Plant"));
        Assert.Equal(1, snapshot.Unlock("Senses"));
        Assert.Equal(4, snapshot.Unlock("Watering"));
        Assert.Equal(5, snapshot.Unlock("Expand"));
    }

    [Fact]
    public void RealSchemaFixtureHasNoWorldPositionOrTileState()
    {
        var fixture = Path.Combine(AppContext.BaseDirectory, "fixtures", "save-real-schema.json");
        var snapshot = _parser.ParseFile(fixture);

        Assert.Null(snapshot.WorldSize);
        Assert.Null(snapshot.DroneX);
        Assert.Null(snapshot.DroneY);
        Assert.Empty(snapshot.Tiles);
        Assert.Equal(43, snapshot.UnlockedLevelCount());
    }

    [Fact]
    public void ParsesTileGroundEntityGrowthAndWaterState()
    {
        const string json = """
        {
          "worldSize": 7,
          "player": { "x": 3, "y": 4 },
          "inventory": { "Carrot": 9 },
          "unlocks": ["carrots_4", "watering_4"],
          "tiles": [
            { "x": 1, "y": 2, "ground": "Soil", "entity": "Carrot", "growth": 0.75, "water": 0.6 }
          ]
        }
        """;

        var snapshot = _parser.Parse(json, "/tmp/save.json", "Farm");

        Assert.Equal(7, snapshot.WorldSize);
        Assert.Equal(3, snapshot.DroneX);
        Assert.Equal(4, snapshot.DroneY);
        var tile = Assert.Single(snapshot.Tiles);
        Assert.Equal("Soil", tile.Ground);
        Assert.Equal("Carrot", tile.Entity);
        Assert.Equal(0.75, tile.Growth);
        Assert.Equal(0.6, tile.Water);
    }

    [Fact]
    public void ItemDeltaUsesBaseline()
    {
        var baseline = new SaveSnapshot();
        baseline.Inventory["Hay"] = 100;
        baseline.Inventory["Carrot"] = 4;
        baseline.Inventory["wood"] = 10;
        var current = new SaveSnapshot();
        current.Inventory["Hay"] = 110;
        current.Inventory["carrot"] = 9;
        current.Inventory["wood"] = 15;

        Assert.Equal(10, current.ItemDelta(baseline, "Hay"));
        Assert.Equal(10, current.ItemDelta(baseline, "Items.Hay"));
        Assert.Equal(5, current.ItemDelta(baseline, "Carrot"));
        Assert.Equal(5, current.ItemDelta(baseline, "Wood"));
    }
}
