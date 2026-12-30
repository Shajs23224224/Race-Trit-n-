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
| `/triton elegir Tritón` | Elige la raza |
| `/triton info` | Nivel, XP y atributos |
| `/triton evolucionar` | Nivel 20 → Abisal; 50 → Soberano |
| `/triton atributo <poder\|marea\|profundidad> [n]` | Daño / espera / duración del Tibunado |
| `/triton caparazon` | Reaplica el Caparazón a los tres conjuntos |
| `/triton abandonar confirmar` | Deja la raza (conserva el nivel) |
| `/burbuja` (etapa 1), `/hidro` y `/tibunado` (etapa 2) | Habilidades |
| `/dominio` (etapa 3) | Activa o desactiva el Dominio |
| `/tritonadmin <xp\|nivel\|evolucion> <jugador> <valor>` | Administración |

## Decisiones y límites
- **Caparazón forzado:** al elegir Tritón y periódicamente durante la sesión, el plugin reemplaza el primer accesorio (índice 3) en los tres conjuntos de equipo por el Caparazón de Neptuno. El accesorio anterior de esa ranura se pierde, según la regla de la raza.
- **Merfolk:** el plugin fuerza el Caparazón de Neptuno en el primer espacio de accesorios de los tres conjuntos, y además aplica Merfolk, Gills y Flipper al estar en agua.
- **Tornados:** Sharknado y Cthulhunado originales son hostiles (dañan a cualquiera), así que se
  representan con Typhoon y MiniSharkron propiedad del servidor.
- **PvP:** el servidor comprueba PvP, equipo, vida, distancia y modo dios antes de enviar el daño.
  La muerte usa el mensaje genérico.
- **Mordida:** el paquete de golpe a NPC no dice qué arma lo causó. Se exige espada en mano, uso
  reciente y objetivo al alcance. Un súbdito golpeando junto a ti mientras usas la espada puede activarla.
- **Tibunado:** el Tempest ocupa un hueco de súbdito y lo controla el cliente (PvP nativo).
- **Rotación:** 15 / 25 / 45 s son la duración de cada fase; configurable.
- Las habilidades no dan experiencia en PvP.
- Si otro plugin (p. ej. ORIGINS) registra `/triton`, TShock ejecuta ambos: cambia `Comando`.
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
