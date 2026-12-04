using System.Collections.Generic;

namespace SmartPantry.Productos;

public class ExternalProductDto
{
    public string? Code { get; set; }
    public string? Name { get; set; }
    public string? Brand { get; set; }
    public string? Category { get; set; }
    public string? Quantity { get; set; }
    public string? ImageUrl { get; set; }
    public bool IsAlreadySaved { get; set; }
    public string? Ingredients { get; set; }
    public string? IngredientsText { get; set; }
    public List<string> AllergenTags { get; set; } = new();
    public List<string> Allergens { get; set; } = new();
    public string? AllergensText { get; set; }
    public List<string> MatchedPreferences { get; set; } = new();
    public bool PreferenceDataAvailable { get; set; }
    public string? NutriScore { get; set; }
    public int? NovaGroup { get; set; }
    public decimal? EnergyKcal100g { get; set; }
    public decimal? Fat100g { get; set; }
    public decimal? Sugars100g { get; set; }
    public decimal? Salt100g { get; set; }
}
