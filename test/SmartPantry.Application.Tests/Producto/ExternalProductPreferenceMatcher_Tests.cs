using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;
using NSubstitute;
using Shouldly;
using SmartPantry.Preferencias;
using Volo.Abp.SettingManagement;
using Xunit;

namespace SmartPantry.Productos;

public class ExternalProductPreferenceMatcher_Tests
{
    [Fact]
    public async Task Should_Report_Matching_Ingredients_And_Allergens()
    {
        var userId = Guid.NewGuid();
        var settingManager = Substitute.For<ISettingManager>();
        var preferences = new PreferenciasAlimentariasDto
        {
            Alergenos = new List<string> { "maní", "leche", "mostaza" }
        };
        settingManager.GetOrNullAsync(
                SmartPantry.Settings.SmartPantrySettings.PreferenciasAlimentarias,
                "U",
                userId.ToString(),
                true)
            .Returns(Task.FromResult<string?>(JsonSerializer.Serialize(preferences)));

        var product = new ExternalProductDto
        {
            IngredientsText = "Azúcar, leche en polvo, cacao",
            Allergens = new List<string> { "en:peanuts" }
        };

        await new ExternalProductPreferenceMatcher(settingManager).ApplyAsync(userId, product);

        product.PreferenceDataAvailable.ShouldBeTrue();
        product.MatchedPreferences.ShouldContain("maní");
        product.MatchedPreferences.ShouldContain("leche");
        product.MatchedPreferences.ShouldNotContain("mostaza");
    }

    [Fact]
    public async Task Should_Indicate_When_Catalog_Has_No_Ingredients_Or_Allergens()
    {
        var userId = Guid.NewGuid();
        var settingManager = Substitute.For<ISettingManager>();
        settingManager.GetOrNullAsync(
                SmartPantry.Settings.SmartPantrySettings.PreferenciasAlimentarias,
                "U",
                userId.ToString(),
                true)
            .Returns(Task.FromResult<string?>(null));

        var product = new ExternalProductDto();

        await new ExternalProductPreferenceMatcher(settingManager).ApplyAsync(userId, product);

        product.PreferenceDataAvailable.ShouldBeFalse();
        product.MatchedPreferences.ShouldBeEmpty();
    }
}
