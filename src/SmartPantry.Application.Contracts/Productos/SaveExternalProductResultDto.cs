using System.Collections.Generic;

namespace SmartPantry.Productos;

public class SaveExternalProductResultDto
{
    public ProductoDto Producto { get; set; } = null!;
    public bool YaExistia { get; set; }
    public bool PreferenceDataAvailable { get; set; }
    public List<string> MatchedPreferences { get; set; } = new();
}
