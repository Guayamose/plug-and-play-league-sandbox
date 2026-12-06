# Cleanse, Clairvoyance y Teleport en 4.20

Estado de QA: 38 escenarios de servidor ejecutados sobre el snapshot D2
`8638D00D55E4093D20A09D181C25D92AFD23F20B0B490E755241038D7E0CE917`.
Pasan 37 casos y 206 de 207 comprobaciones, sin errores ni excepciones del motor.
Queda un fallo reproducible del motor al retirar el segundo buff superpuesto de
protección de Teleport: desaparece también la protección del primer canal.
El caso `tp_multi_cancel_second` se conserva fallando hasta corregir y repetir;
no se considera completo por compilar el harness ni por encontrar sus clases.

## Referencias y procedencia

- Referencia oficial: [Riot Data Dragon 4.20.1, invocadores](https://ddragon.leagueoflegends.com/cdn/4.20.1/data/en_US/summoner.json),
  conservada en `work/league-sandbox/shared-content/summoner-4.20.1.json`;
  SHA256 `6E2077BEBE889F34B8E27E01DBB7E0B9CC61A8E0B799CDF1226F498751559FC5`.
- Datos del paquete local: `Spells/SummonerBoost`, `SummonerClairvoyance`,
  `SummonerTeleport` y `TeleportCancel` bajo `Content/LeagueSandbox-Default`.
- Chronobreak `6dcac298fb641547f69d4a9d8c5160165484e7a2`,
  `CBProject-Converted/Spells/{SummonerBoost,SummonerClairvoyance,SummonerTeleport,TeleportCancel,Teleport_Target,Teleport_Turret,SummonerDot}.cs`.
  La raíz declara AGPL v3; los archivos adaptados lo indican.
- Jorge `74f9720dd1873385ecf3cf56cfaedad516b180f7`,
  `Characters/Global/SummonerTeleport.cs`. GameServerLib declara GPL-3.0-or-later;
  no se encontró licencia independiente para ese paquete de scripts.
- Las notas de Riot para [4.4, reproducidas por Surrender at 20](https://www.surrenderat20.net/2014/03/patch-44-notes.html?m=1),
  documentan el cooldown de cancelación de 200 s. Las notas para
  [4.10, reproducidas por Nerfplz](https://www.nerfplz.com/2014/06/official-patch-410-notes-released.html),
  elevan a 240 s el cooldown de Teleport sobre torre.

El donante Converted es anterior a varios valores 4.20: sus 4 s/1400/70 s de
Clairvoyance, 4 s de Teleport y 180 s de cancelación no se copiaron. La referencia
oficial contiene contradicciones internas: describe Clairvoyance durante 5 s
pero conserva `f1=4`; describe Teleport con 3.5 s pero conserva `f1=4`.
Se priorizan las descripciones 4.20.1 y los valores concordantes de los datos
locales. No se aplican Cleanse moderno de 75%, Teleport de 4 s ni haste posterior.

## Cleanse — SummonerBoost

Cooldown base 210 s. Se activa sobre su dueño y no interrumpe un canal previo.
El motor debe permitir su uso bajo los CC habilitados por `CanCastWhileDisabled`,
conservar los listeners de validación y rechazar supresión/estasis/muerte.

Retira buffs de stun, silencio, root, slow, blind, charm, fear/flee, taunt,
polymorph, sleep y disarm. No borra airborne, supresión, nearsight, marcas,
reducciones defensivas ni cualquier DOT por el mero hecho de ser un debuff.
Retira los componentes de Exhaust y el DOT de Ignite.

Ignite necesita una adaptación explícita: el buff local reúne daño y reducción
de curación. La fuente Converted aplica `SummonerDot` y `GrievousWound` por
separado y Cleanse elimina solamente el primero. Antes de retirar el buff local,
se conserva su 50% de anticuración en un buff exclusivo durante el tiempo restante;
no se reinician los cinco segundos ni se modifica el archivo de Ignite.

El buff posterior dura 3 s y multiplica por .35 la duración de nuevos CC
removibles enemigos antes de que el motor aplique la tenacidad ordinaria. Así,
un stun de 2 s queda en .7 s, o .455 s con tenacidad 35%. No reduce airborne,
supresión, nearsight ni debuffs no CC. Al expirar o morir se retira el listener.
Las máscaras de CC se recalculan sin avanzar el reloj y sin forzar flags globales.

## Clairvoyance — SummonerClairvoyance

Cooldown base 55 s; alcance de lanzamiento 25000 y radio 1200 de los datos
locales. Crea una `Region` real de visión para el equipo durante 5 s. No concede
true sight ni revela enemigos fuera del área. La región tiene vida propia:
morir el lanzador no la elimina. Instancias y expiraciones no comparten estado.
No interrumpe un canal previo del lanzador.

## Teleport — SummonerTeleport

Canal nativo de 3.5 s. Destinos permitidos: torres aliadas, incluidas las
destruidas retenidas como anclas, y minions/wards aliados vivos. Rechaza campeones,
enemigos, objetivos ausentes y minions muertos antes de gastar recursos o crear
el canal. La reactivación para cancelar no necesita un objetivo y tiene un
bloqueo inicial de 1 s, como el reemplazo `TeleportCancel` del donante.

| Resultado | Cooldown base |
| --- | --- |
| Finalizar sobre minion/ward | 300 s |
| Finalizar sobre torre | 240 s |
| Cancelar/interrumpir | 200 s |

La reducción específica de cooldown de invocadores se aplica a esos valores;
el CDR ordinario de habilidades no los reduce. La selección del cooldown se
guarda en el `SpellData` clonado de ese lanzamiento, nunca en la plantilla global.

El objetivo minion/ward se inmoviliza y protege durante el canal mediante un buff
con contribuciones independientes; dos casters sobre un mismo objetivo no deben
retirar la protección del otro al cancelar uno. Un ward de destino se revela a
los equipos mediante una región vinculada exclusivamente a ese objetivo.
Finalización, cancelación, muerte del caster y pérdida del objetivo limpian
partículas, listeners, marcador y la contribución de protección correspondiente.
Un minion muerto/retirado cancela; una torre destruida permanece como ancla válida.
No se añade `SummonerTeleportHaste`.

El punto de llegada utiliza la posición del objetivo, como el donante Jorge,
y la corrección de terreno/colisión del motor. Converted elegía un punto aleatorio
en torno al destino. La geometría histórica exacta del punto de llegada y la
paridad visual siguen pendientes de contraste; no se inventa un radio nuevo.

## Pruebas y alcance

`tools/SharedContentTests/SummonersRemaining/SummonersRemaining.csproj` ejecuta
un mundo nuevo por proceso y caso, enumerado en `cases.json`. Recibe
`<config.json> <result.json> [port] [case]`; la configuración necesita dos aliados
y tres enemigos. Conserva mana/cooldowns normales, usa semilla 420, prepara
posiciones/stats y pasa los lanzamientos por los handlers reales.

Los escenarios incluyen CC simultáneos, alivio inmediato, listener de Exhaust,
DOT frente a anticuración, expiración y tenacidad multiplicativa, marcas y
excepciones, independencia entre casters, no interrumpir TP con Cleanse/CV,
visión de equipo/stealth/radio/vida de regiones, destinos vivos y torre destruida,
3.5 s de canal, cancelación temprana/válida, CC, muerte, muerte del objetivo,
dos canales sobre un mismo minion, objetivos distintos y rechazos sin efecto.
Cada JSON registra observaciones, hash del runtime, errores/excepciones del motor,
fallos y `passed_all`; un fallo termina con código distinto de cero.

Las muertes de fixtures de objetivo/turret invocan el lifecycle real tras fijar
su estado; no pretenden certificar un ataque legal a través de la invulnerabilidad
de Teleport o la progresión de protección de estructuras. Las partidas completas
y la batería cruzada posterior siguen siendo una aceptación separada.
