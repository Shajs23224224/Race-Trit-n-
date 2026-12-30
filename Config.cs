using Newtonsoft.Json;

namespace Triton;

public sealed class AbilityConfig
{
    public int Dano;
    public int Cantidad = 1;
    public float Velocidad = 10f;
    public double EsperaSegundos;
    public double DuracionSegundos;
    public int Etapa = 1;
}

public sealed class BiteConfig
{
    public int DanoBase = 15;
    public double PorcentajeDelGolpe = 0.25;
    public int DanoMaximo = 120;
    public double EsperaSegundos = 0.5;
    public float Velocidad = 12f;
}

public sealed class DominionConfig
{
    public float RadioPixeles = 320f;          // 20 tiles
    public bool Automatico = true;
    public int BurbujasSegundos = 15;
    public int SharknadoSegundos = 25;
    public int CthulhunadoSegundos = 45;
    public int PausaSegundos = 0;
    public int DanoBurbuja = 30;
    public int DanoSharknado = 40;
    public int DanoCthulhunado = 55;
    public int MaxObjetivos = 3;
    public int InmunidadTicks = 40;
}

public sealed class Config
{
    public string Comando = "triton";            // requiere reiniciar si cambia
    public bool EntregarCaparazonDeNeptuno = true;
    public int NivelAbisal = 20;
    public int NivelSoberano = 50;
    public int NivelMaximo = 80;
    public int XpBase = 100;
    public double XpPorVidaNpc = 0.25;
    public int XpMaximaPorNpc = 2500;
    public double[] MultiplicadorEtapa = { 1.0, 1.25, 1.5 };
    // Burbuja, Hidro, Tibunado y Dominio atacan solos con este intervalo.
    public bool AtaquesAutomaticos = true;
    public double IntervaloAutomaticoSegundos = 0.5;
    public float RangoAutomaticoPixeles = 480f;   // 30 tiles
    public BiteConfig Mordida = new();
    // Daño independiente para el proyectil automático ID 408 de los tridentes.
    public int DanoBaseTridente = 150;
    public double PorcentajeGolpeTridente = 1.0;
    public int DanoMaximoTridente = 1000;
    public AbilityConfig Burbuja = new() { Dano = 25, Cantidad = 6, Velocidad = 8, EsperaSegundos = 8, Etapa = 1 };
    public AbilityConfig Hidro = new() { Dano = 40, Cantidad = 3, Velocidad = 10, EsperaSegundos = 10, Etapa = 2 };
    public AbilityConfig Tibunado = new() { Dano = 35, DuracionSegundos = 15, EsperaSegundos = 60, Etapa = 2 };
    public DominionConfig Dominio = new();
    public int[] EspadasExtra = Array.Empty<int>();
    public int[] EspadasExcluidas = Array.Empty<int>();
    // Armas de asta de Terraria 1.4.5: lanzas, tridentes, picas y alabardas.
    public int[] ArmasTridente = { 280, 5687, 4061, 277, 802, 2332, 274, 537, 1186, 390, 1193, 406, 1200, 550, 3836, 1228, 756, 2331, 1947 };

    public int TicksAutomaticos() => Math.Max(1, (int)Math.Round(IntervaloAutomaticoSegundos * 60));

    public static Config Load(string path)
    {
        Config c = File.Exists(path)
            ? JsonConvert.DeserializeObject<Config>(File.ReadAllText(path)) ?? new Config()
            : new Config();
        c.Validate();
        File.WriteAllText(path, JsonConvert.SerializeObject(c, Formatting.Indented));
        return c;
    }

    private void Validate()
    {
        if (string.IsNullOrWhiteSpace(Comando) || Comando.Equals("raza", StringComparison.OrdinalIgnoreCase)) Comando = "triton";
        if (MultiplicadorEtapa == null || MultiplicadorEtapa.Length != 3)
            MultiplicadorEtapa = new[] { 1.0, 1.25, 1.5 };
        Mordida ??= new(); Burbuja ??= new(); Hidro ??= new(); Tibunado ??= new(); Dominio ??= new();
        IntervaloAutomaticoSegundos = Math.Clamp(IntervaloAutomaticoSegundos, 0.1, 60);
        RangoAutomaticoPixeles = Math.Clamp(RangoAutomaticoPixeles, 64f, 1600f);
        DanoBaseTridente = Math.Clamp(DanoBaseTridente, 1, 1000);
        PorcentajeGolpeTridente = Math.Clamp(PorcentajeGolpeTridente, 0, 10);
        DanoMaximoTridente = Math.Clamp(DanoMaximoTridente, DanoBaseTridente, 1000);
        EspadasExtra ??= Array.Empty<int>();
        EspadasExcluidas ??= Array.Empty<int>();
        ArmasTridente ??= new[] { 280, 5687, 4061, 277, 802, 2332, 274, 537, 1186, 390, 1193, 406, 1200, 550, 3836, 1228, 756, 2331, 1947 };
        NivelMaximo = Math.Clamp(NivelMaximo, 1, 500);
        XpBase = Math.Max(1, XpBase);
        XpMaximaPorNpc = Math.Max(1, XpMaximaPorNpc);
        Burbuja.Cantidad = Math.Clamp(Burbuja.Cantidad, 1, 12);
        Hidro.Cantidad = Math.Clamp(Hidro.Cantidad, 1, 6);
        Mordida.EsperaSegundos = Math.Max(0.15, Mordida.EsperaSegundos);
        Tibunado.DuracionSegundos = Math.Clamp(Tibunado.DuracionSegundos, 2, 120);
        Dominio.RadioPixeles = Math.Clamp(Dominio.RadioPixeles, 16f, 1600f);
        Dominio.MaxObjetivos = Math.Clamp(Dominio.MaxObjetivos, 1, 8);
        Dominio.InmunidadTicks = Math.Max(20, Dominio.InmunidadTicks);
        Dominio.BurbujasSegundos = Math.Max(1, Dominio.BurbujasSegundos);
        Dominio.SharknadoSegundos = Math.Max(1, Dominio.SharknadoSegundos);
        Dominio.CthulhunadoSegundos = Math.Max(1, Dominio.CthulhunadoSegundos);
    }
}
