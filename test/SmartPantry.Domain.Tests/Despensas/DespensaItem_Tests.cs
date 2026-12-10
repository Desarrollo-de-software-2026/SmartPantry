using System;
using Shouldly;
using SmartPantry.Despensa;
using Xunit;

namespace SmartPantry.Despensas;

public class DespensaItem_Tests
{
    [Fact]
    public void Agregar_item_lo_asocia_a_la_despensa_y_lo_expone_en_la_lista()
    {
        var despensaId = Guid.NewGuid();
        var item = new ItemDespensa(Guid.NewGuid(), Guid.NewGuid());
        var despensa = new Despensa(despensaId, Guid.NewGuid());

        despensa.AgregarItem(item);

        item.DespensaId.ShouldBe(despensaId);
        despensa.Items.ShouldContain(item);
    }

    [Fact]
    public void Agregar_item_nulo_falla_con_error_claro()
    {
        var despensa = new Despensa(Guid.NewGuid(), Guid.NewGuid());

        Should.Throw<ArgumentNullException>(() => despensa.AgregarItem(null!));
    }

    [Fact]
    public void Un_item_no_puede_asignarse_a_dos_despensas_distintas()
    {
        var item = new ItemDespensa(Guid.NewGuid(), Guid.NewGuid());
        var primera = new Despensa(Guid.NewGuid(), Guid.NewGuid());
        var segunda = new Despensa(Guid.NewGuid(), Guid.NewGuid());
        primera.AgregarItem(item);

        Should.Throw<InvalidOperationException>(() => segunda.AgregarItem(item));
    }

    [Fact]
    public void Actualizar_item_guarda_cantidad_fecha_nota_y_consumo()
    {
        var cantidad = new Cantidad(2, "kg");
        var fecha = new FechaVencimiento(new DateTime(2027, 5, 1));
        var item = new ItemDespensa(Guid.NewGuid(), Guid.NewGuid());

        item.ActualizarCantidad(cantidad);
        item.ActualizarFechaVencimiento(fecha);
        item.ActualizarNota("  usar para la cena  ");
        item.MarcarComoConsumido();

        item.Cantidad.ShouldBe(cantidad);
        item.FechaVencimiento.ShouldBe(fecha);
        item.Nota.Texto.ShouldBe("usar para la cena");
        item.EstaConsumido.ShouldBeTrue();
    }

    [Fact]
    public void Actualizar_nota_nula_la_normaliza_a_texto_vacio()
    {
        var item = new ItemDespensa(Guid.NewGuid(), Guid.NewGuid());

        item.ActualizarNota(null!);

        item.Nota.Texto.ShouldBe(string.Empty);
    }
}
