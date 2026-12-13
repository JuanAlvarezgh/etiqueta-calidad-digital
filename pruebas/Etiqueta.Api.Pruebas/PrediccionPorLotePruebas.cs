using Etiqueta.Api.Tablero;

namespace Etiqueta.Api.Pruebas;

// Cuándo un problema es «propio» de un tipo de carro y no una casualidad de los números.
public class PrediccionPorLotePruebas
{
    [Theory]
    // Kwid a México: 62 de 1.144 con rayón en la puerta trasera, cuando en la planta es el 1,1 %.
    [InlineData(62, 1144, 0.011, true)]
    // Duster 4X4: 51 de 959 con deformación atrás, contra 1,1 % en la planta.
    [InlineData(51, 959, 0.011, true)]
    // Logan: 7 de 767 contra 0,4 %: más del doble, pero se esperaban 3 y es casualidad.
    [InlineData(7, 767, 0.004, false)]
    // Pocos casos: 4 carros nunca alcanzan, aunque en la planta no pase.
    [InlineData(4, 50, 0.0, false)]
    // Un problema que en la planta casi no pasa y aquí aparece en 6 de 30.
    [InlineData(6, 30, 0.002, true)]
    // Un problema común que aquí pasa igual que en la planta.
    [InlineData(120, 1000, 0.11, false)]
    public void Un_problema_es_propio_solo_si_pasa_claramente_mas_que_en_la_planta(int casos, int carros, double tasaPlanta, bool propio)
    {
        Assert.Equal(propio, ServicioLotes.EsPropio(casos, carros, tasaPlanta));
    }
}
