# Tritón — Raza Abisal (v0.2.0)

Plugin para TShock 6.2.1 / Terraria 1.4.5.8 (.NET 9).

**Estado: los cambios de la v0.2.0 todavía no se han compilado ni probado en el juego.** La DLL se genera como artefacto de GitHub Actions.

## Compilar desde el teléfono (GitHub Actions)
1. Crea un repositorio y sube a la raíz todos los .cs, `Triton.csproj` y este README.
2. "Add file → Create new file", nombre `.github/workflows/build.yml`, y pega su contenido.
3. Pestaña Actions → build → descarga el artefacto `Triton` (contiene `Triton.dll`).
4. Si falla, copia las líneas que dicen `error CS...`.

Con PC: `dotnet build -c Release`.

La compilación automatizada se ejecuta con cada push y publica el artefacto `Triton` que contiene `Triton.dll`.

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
- **Ataques automáticos:** cada 0,5 s, si hay un enemigo a la vista a 30 tiles o menos (PvP o NPC hostil), se lanzan Burbuja (etapa 1) e Hidro (etapa 2). El Tibunado se invoca solo cuando su espera termina (el Tempest dispara por su cuenta). Se ajusta con `AtaquesAutomaticos`, `IntervaloAutomaticoSegundos` y `RangoAutomaticoPixeles` en `config.json`. Los comandos siguen funcionando.
- **Dominio:** dispara con el mismo intervalo; sigue atacando solo a jugadores en PvP.
- **Caparazón forzado:** al elegir Tritón y periódicamente durante la sesión, el plugin reemplaza el primer accesorio (índice 3) en los tres conjuntos de equipo por el Caparazón de Neptuno. El accesorio anterior de esa ranura se pierde, según la regla de la raza.
- **Merfolk:** el plugin fuerza el Caparazón de Neptuno en el primer espacio de accesorios de los tres conjuntos, y además aplica Merfolk, Gills y Flipper al estar en agua.
- **Tornados:** Sharknado y Cthulhunado originales son hostiles (dañan a cualquiera), así que se
  representan con Typhoon y MiniSharkron propiedad del servidor.
- **PvP:** el servidor comprueba que ambos jugadores estén vivos, hostiles, en equipos distintos y que el objetivo no esté en modo dios ni inmune. Dominio limita además los objetivos a su radio. La muerte usa el mensaje genérico.
- **Proyectil automático de tridente:** al golpear con un arma incluida en la lista de tridentes, Tritón dispara el proyectil vanilla ID `408` hacia el objetivo a velocidad `32`. Espadas y otras armas no activan este disparo; tiene cooldown independiente de 0,5 s y su propio daño (`DanoBaseTridente`, `PorcentajeGolpeTridente`, `DanoMaximoTridente`). Atraviesa bloques y enemigos, golpea una vez a cada uno y dura 0,5 s. El juego del cliente puede mostrar el tiburón rompiéndose contra una pared; reaparece al otro lado.
- **Propulsión Abisal:** usa el buff nativo Swiftness y los modificadores nativos de velocidad máxima/aceleración de Terraria. El efecto base es permanente; cada 60 s se activa un impulso de 6 s con bonificación superior y estela azul/cian. No modifica `position` ni `velocity`, no realiza teletransportes y no envía paquetes de corrección de posición.
- **Mordida:** el evento de golpe no identifica el arma causante. El plugin registra el arma y la ventana de ataque desde `itemAnimation`/`itemTime`, exige que siga seleccionada la misma espada y valida alcance y cooldown. Esto reduce falsos positivos, aunque el evento no permite demostrar de forma absoluta qué entidad causó el golpe.
- **Proyectiles:** Bubble, Typhoon y MiniSharkron se crean desde el servidor, se configuran como amistosos y no hostiles, y se sincronizan a los clientes. El servidor detecta los impactos, aplica el daño a NPC y jugadores y lo envía a los clientes.
- **Tibunado:** invoca el minion Tempest asociado al jugador. Su IA de minion se ejecuta con el comportamiento nativo de Terraria; debe probarse en multijugador para descartar diferencias de sincronización.
- **Rotación:** 15 / 25 / 45 s son la duración de cada fase; configurable.
- Las habilidades no dan experiencia en PvP.
- El comando predeterminado `/triton` evita el conflicto habitual con `/raza` de ORIGINS. Si otro plugin usa `/triton`, cambia `Comando` en `config.json`.
- Jugadores con Terraria 1.4.6 no pueden entrar a un servidor 1.4.5.8.

## Verificación
Comprobado en fuentes públicas: existencia de los paquetes NuGet TShock/TSAPI 6.2.1 y sus
dependencias; eventos `NPCStrike` y `PlayerDamage` (rama general-devel de TShock).
La v0.1.0 compiló con .NET 9 / TShock 6.2.1 en GitHub Actions; la v0.2.0 está pendiente de compilar.
Pendiente de prueba en juego: transformación visual, cambio de loadouts, daño real de habilidades, PvP y sincronización Android/PC.

## Pruebas con 3 clientes (incluye un Android y un PC)
- [ ] Elegir raza, reconectar y reiniciar: el perfil persiste.
- [ ] Entrar/salir del agua con y sin caparazón; los demás ven la transformación.
- [ ] Mordida contra NPC y en PvP; una sola por intervalo, sin cadena.
- [ ] `/burbuja` y `/hidro` dañan NPC; en PvP solo a enemigos.
- [ ] `/tibunado`: aparece Tempest, ataca y desaparece a tiempo, también al morir.
- [ ] Dominio: sin PvP, mismo equipo o fuera de 20 tiles no hay daño.
- [ ] Desconectar durante el Dominio y el Tibunado: no quedan proyectiles.
- [ ] Ningún aviso de TShock sobre proyectiles (MaxProjDamage, bans).
