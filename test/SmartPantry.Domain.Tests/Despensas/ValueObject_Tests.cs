using System;
using SmartPantry.Despensa;
using Shouldly;
using Xunit;

namespace SmartPantry.Despensas;

public class ValueObject_Tests
{
    [Fact]
    public void Cantidad_uses_amount_and_unit_as_its_identity()
    {
        new Cantidad(2, "kg").ValueEquals(new Cantidad(2, "kg")).ShouldBeTrue();
        new Cantidad(2, "kg").ValueEquals(new Cantidad(2, "u")).ShouldBeFalse();
    }

    [Fact]
    public void FechaVencimiento_uses_date_as_its_identity()
    {
        new FechaVencimiento(new DateTime(2027, 5, 1))
            .ValueEquals(new FechaVencimiento(new DateTime(2027, 5, 1))).ShouldBeTrue();
        new FechaVencimiento(new DateTime(2027, 5, 1))
            .ValueEquals(new FechaVencimiento(new DateTime(2027, 5, 2))).ShouldBeFalse();
    }

    [Fact]
    public void Nota_uses_text_as_its_identity()
    {
        new Nota("para la receta").ValueEquals(new Nota("para la receta")).ShouldBeTrue();
        new Nota("para la receta").ValueEquals(new Nota("otra nota")).ShouldBeFalse();
    }
}
