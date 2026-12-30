# Tritón — Raza Abisal (v0.1.0)

Plugin para TShock 6.2.1 / Terraria 1.4.5.8 (.NET 9).

**Estado: sin compilar y sin probar en servidor.** El ZIP contiene el código fuente, no `Triton.dll`.

## Compilar desde el teléfono (GitHub Actions)
1. Crea un repositorio y sube a la raíz todos los .cs, `Triton.csproj` y este README.
2. "Add file → Create new file", nombre `.github/workflows/build.yml`, y pega su contenido.
3. Pestaña Actions → build → descarga el artefacto `Triton` (contiene `Triton.dll`).
4. Si falla, copia las líneas que dicen `error CS...`.

Con PC: `dotnet build -c Release`.

## Instalar
Copia `Triton.dll` a `ServerPlugins`, reinicia y ejecuta:

    /group addperm default triton.use
    /group addperm <grupo-admin> triton.admin

Datos en `tshock/triton/` (`config.json`, `triton.sqlite`). `/reload` recarga la configuración.

## Comandos
| Comando | Efecto |
|---|---|
| `/raza elegir Tritón` | Elige la raza |
| `/raza info` | Nivel, XP y atributos |
| `/raza evolucionar` | Nivel 20 → Abisal; 50 → Soberano |
| `/raza atributo <poder\|marea\|profundidad> [n]` | Daño / espera / duración del Tibunado |
| `/raza caparazon` | Entrega pendiente del Caparazón |
| `/raza abandonar confirmar` | Deja la raza (conserva el nivel) |
| `/burbuja` (etapa 1), `/hidro` y `/tibunado` (etapa 2) | Habilidades |
| `/dominio` (etapa 3) | Activa o desactiva el Dominio |
| `/tritonadmin <xp\|nivel\|evolucion> <jugador> <valor>` | Administración |

## Decisiones y límites
- **Merfolk:** según entiendo el cliente vanilla, la transformación visual depende de tener
  equipado el Caparazón de Neptuno (o Moon/Celestial Shell); el buff enviado por el servidor no
  basta. No pude leer esa parte del código para confirmarlo. El plugin entrega el caparazón una vez
  por cuenta y además aplica Merfolk, Gills y Flipper al estar en agua.
- **Tornados:** Sharknado y Cthulhunado originales son hostiles (dañan a cualquiera), así que se
  representan con Typhoon y MiniSharkron propiedad del servidor.
- **PvP:** el servidor comprueba PvP, equipo, vida, distancia y modo dios antes de enviar el daño.
  La muerte usa el mensaje genérico.
- **Mordida:** el paquete de golpe a NPC no dice qué arma lo causó. Se exige espada en mano, uso
  reciente y objetivo al alcance. Un súbdito golpeando junto a ti mientras usas la espada puede activarla.
- **Tibunado:** el Tempest ocupa un hueco de súbdito y lo controla el cliente (PvP nativo).
- **Rotación:** 15 / 25 / 45 s son la duración de cada fase; configurable.
- Las habilidades no dan experiencia en PvP.
- Si otro plugin (p. ej. ORIGINS) registra `/raza`, TShock ejecuta ambos: cambia `Comando`.
- Jugadores con Terraria 1.4.6 no pueden entrar a un servidor 1.4.5.8.

## Verificación
Comprobado en fuentes públicas: existencia de los paquetes NuGet TShock/TSAPI 6.2.1 y sus
dependencias; eventos `NPCStrike` y `PlayerDamage` (rama general-devel de TShock).
Pendiente de la compilación: firmas de Terraria/OTAPI y nombres de constantes.
Pendiente de prueba en juego: todo el comportamiento de cliente y multijugador.

## Pruebas con 3 clientes (incluye un Android y un PC)
- [ ] Elegir raza, reconectar y reiniciar: el perfil persiste.
- [ ] Entrar/salir del agua con y sin caparazón; los demás ven la transformación.
- [ ] Mordida contra NPC y en PvP; una sola por intervalo, sin cadena.
- [ ] `/burbuja` y `/hidro` dañan NPC; en PvP solo a enemigos.
- [ ] `/tibunado`: aparece Tempest, ataca y desaparece a tiempo, también al morir.
- [ ] Dominio: sin PvP, mismo equipo o fuera de 20 tiles no hay daño.
- [ ] Desconectar durante el Dominio y el Tibunado: no quedan proyectiles.
- [ ] Ningún aviso de TShock sobre proyectiles (MaxProjDamage, bans).
