using FluentAssertions;
using JiaHu.Core.Data;
using JiaHu.Core.Models;

namespace Game.Tests;

public static class TestCatalogFixture
{
    public static GameCatalog Load()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "data", "spike01_catalog.json");
        return CatalogLoader.LoadFromFile(path);
    }
}

public class CatalogTests
{
    [Fact]
    public void Spike01Catalog_ShouldLoadAndPassValidation()
    {
        var catalog = TestCatalogFixture.Load();

        catalog.ActiveSkills.Should().HaveCountGreaterThanOrEqualTo(6);
        catalog.InternalArts.Should().HaveCountGreaterThanOrEqualTo(4);
        catalog.PassiveRules.Should().HaveCountGreaterThanOrEqualTo(6);
        catalog.Formations.Should().HaveCountGreaterThanOrEqualTo(3);
        catalog.PlayerPresets.Should().HaveCountGreaterThanOrEqualTo(3);
        catalog.Stages.Should().HaveCountGreaterThanOrEqualTo(3);
    }

    [Fact]
    public void CatalogLoader_ShouldRejectBrokenSkillReference()
    {
        const string badJson = """
        {
          "schemaVersion": 1,
          "activeSkills": [],
          "internalArts": [],
          "passiveRules": [],
          "formations": [],
          "disciples": [
            {
              "id": "d1",
              "name": "Test",
              "defaultActiveSkillId": "missing_skill",
              "defaultInternalArtId": "missing_internal",
              "defaultPassiveRuleId": "missing_passive"
            }
          ],
          "playerPresets": [],
          "stages": []
        }
        """;

        var act = () => CatalogLoader.LoadFromJson(badJson);
        act.Should().Throw<InvalidDataException>().WithMessage("*missing_skill*");
    }
}
