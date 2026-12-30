# Tritón — Raza Abisal (v0.1.0)

Plugin para TShock 6.2.1 / Terraria 1.4.5.8 (.NET 9).

**Estado: compilación automatizada correcta; pruebas dentro del juego todavía pendientes.** La DLL se genera como artefacto de GitHub Actions.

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
- **PvP:** el servidor comprueba que ambos jugadores estén vivos, hostiles, en equipos distintos y que el objetivo no esté en modo dios ni inmune. Dominio limita además los objetivos a su radio. La muerte usa el mensaje genérico.
- **Proyectil automático de tiburón:** al golpear con cualquier arma de asta de Terraria (lanza, tridente, pica o alabarda), Tritón dispara un MiniSharkron hacia el objetivo. Espadas y otras armas no activan este disparo; tiene cooldown independiente de 0,5 s y usa la escala de daño de Mordida.
- **Propulsión Abisal:** Tritón obtiene desplazamiento horizontal permanente con microdesplazamientos server-side invisibles (paso de 1,5 px cada 6 ticks, sujeto a colisión). Cada 60 s se activa un impulso automático de 6 s, con velocidad horizontal elevada y pequeños efectos visuales de agua azul sincronizados mediante proyectiles nativos no dañinos. El movimiento se limita durante monturas, agarres y muerte; requiere pruebas en clientes Android/PC para ajustar la sincronización y descartar correcciones de posición.
- **Mordida:** el evento de golpe no identifica el arma causante. El plugin registra el arma y la ventana de ataque desde `itemAnimation`/`itemTime`, exige que siga seleccionada la misma espada y valida alcance y cooldown. Esto reduce falsos positivos, aunque el evento no permite demostrar de forma absoluta qué entidad causó el golpe.
- **Proyectiles:** Bubble, Typhoon y MiniSharkron se crean desde el servidor, se configuran como amistosos y no hostiles, y se sincronizan a los clientes. El daño a NPC depende de la colisión nativa de Terraria; el PvP se valida y aplica por el servidor.
- **Tibunado:** invoca el minion Tempest asociado al jugador. Su IA de minion se ejecuta con el comportamiento nativo de Terraria; debe probarse en multijugador para descartar diferencias de sincronización.
- **Rotación:** 15 / 25 / 45 s son la duración de cada fase; configurable.
- Las habilidades no dan experiencia en PvP.
- El comando predeterminado `/triton` evita el conflicto habitual con `/raza` de ORIGINS. Si otro plugin usa `/triton`, cambia `Comando` en `config.json`.
- Jugadores con Terraria 1.4.6 no pueden entrar a un servidor 1.4.5.8.

## Verificación
Comprobado en fuentes públicas: existencia de los paquetes NuGet TShock/TSAPI 6.2.1 y sus
dependencias; eventos `NPCStrike` y `PlayerDamage` (rama general-devel de TShock).
Compilado con .NET 9 / TShock 6.2.1 en GitHub Actions: 0 advertencias y 0 errores en la compilación validada.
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
