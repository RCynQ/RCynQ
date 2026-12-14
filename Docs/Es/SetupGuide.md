# Guía de configuración de RCynQ

[English](../En/SetupGuide.md) · [Deutsch](../De/SetupGuide.md) · **Español** · [Français](../Fr/SetupGuide.md) · [Português](../Pt/SetupGuide.md) · [Русский](../Ru/SetupGuide.md)

Participan tres equipos:

| Nodo | Equipo |
|---|---|
| **Workstation** | donde editas el proyecto |
| **Origin** | donde están los repositorios privados |
| **Relay** | uno al que llegan los otros dos |

Sigue los pasos en orden. Donde un paso tiene variantes, elige la que corresponda al equipo.

## 1. Comprueba quién llega a quién

| Desde | Hacia | Puerto |
|---|---|---|
| Workstation | Relay | 22 |
| Origin | Relay | 22 |
| Relay | Origin | 22 (variante A del paso 3) o 18444 (variante B) |
| Relay | Workstation | 22 (variante A) o 18444 (variante B) |

Cómo se alcanzan los equipos (red local, cualquier VPN, dirección pública) lo decides tú; RCynQ solo necesita que las direcciones respondan. Anota la dirección de cada equipo tal como la ve su vecino.

**Sin Relay.** Si la Workstation y el Origin se alcanzan directamente, sáltate el paso 4 y toda mención del Relay.

## 2. Instala

En cada equipo, una de estas opciones:

| Sistema | Paquete | Dónde quedan los ajustes y los datos |
|---|---|---|
| Windows | `RCynQ-<version>-setup.exe`, **instalar solo para mí** (la opción por defecto): en `%LOCALAPPDATA%\Programs\RCynQ`, sin permisos de administrador | `config` y `data` dentro de la instalación |
| Windows | `RCynQ-<version>-setup.exe`, **instalar para todos los usuarios**: en `Program Files`, Windows pide permisos de administrador | `%APPDATA%\RCynQ` y `%LOCALAPPDATA%\RCynQ` de cada usuario |
| Windows | `RCynQ-<version>-win-x64.zip`: descomprímelo en una carpeta con permiso de escritura, por ejemplo `C:\RCynQ`, no en `Program Files` | `config` y `data` junto al programa |
| Debian, Ubuntu | `RCynQ-<version>-linux-x64.deb`: `sudo apt install ./RCynQ-<version>-linux-x64.deb`; Git y el cliente SSH se instalan con él | `~/.config/RCynQ` y `~/.local/share/RCynQ` de cada usuario |
| Linux, macOS | `RCynQ-<version>-<platform>.tar.gz`: descomprímelo en una carpeta con permiso de escritura, por ejemplo `~/rcynq` | `config` y `data` junto al programa |

Después inicia RCynQ: desde el menú Inicio o `RCynQ.exe` (Windows), desde el menú de aplicaciones o `rcynq-ui` (`.deb`),
`./RCynQ.sh` (archivos para Linux y macOS). El `README.txt` del paquete dice lo mismo para su sistema.

En la Workstation y el Origin instala Git y compruébalo: `git --version`.

Usa un paquete limpio para cada equipo. No copies una carpeta en la que RCynQ ya se haya ejecutado: sus carpetas `config` y `data` son la identidad de ese nodo.

**Versiones nuevas.** Unos segundos después del inicio y luego una vez al día, RCynQ lee la lista de versiones publicadas en su sitio web. Cuando sale una versión más reciente, un aviso en la ventana ofrece **Abrir el sitio web** (las descargas del proyecto) o **No recordarme esta versión**; una versión posterior se vuelve a ofrecer. La cruz de la derecha cierra el aviso hasta el próximo inicio. Nada se descarga ni se instala por sí solo, y no se envía nada sobre usted ni sobre sus nodos. **Ajustes → Actualizaciones** muestra el resultado de la última comprobación, comprueba a petición y desactiva las comprobaciones.

## 3. Elige cómo acepta conexiones el nodo

El Relay usa siempre la variante A. Para la Workstation y el Origin elige en cada equipo.

### Variante A — servidor SSH

Lo más rápido: **Rol y nodos → Exportar la configuración → Instalar el servidor SSH** (o `rcynq ssh install-server`) y confirmar la solicitud de administrador. RCynQ instala, inicia y abre el servidor por sí mismo; si no es posible, muestra los comandos para ejecutarlos a mano. Los comandos de abajo hacen lo mismo a mano.

**Windows** (PowerShell como administrador):

```powershell
Add-WindowsCapability -Online -Name OpenSSH.Server~~~~0.0.1.0
Set-Service -Name sshd -StartupType Automatic
Start-Service sshd
```

Si el primer comando falla con `0x800f0954`, instala `OpenSSH-Win64-*.msi` de las [versiones de Win32-OpenSSH](https://github.com/PowerShell/Win32-OpenSSH/releases) con `msiexec /i <archivo> ADDLOCAL=Server`, inicia el servicio como arriba y abre el puerto:

```powershell
New-NetFirewallRule -Name sshd -DisplayName 'OpenSSH Server (sshd)' -Enabled True -Direction Inbound -Protocol TCP -Action Allow -LocalPort 22
```

**Linux:**

```bash
sudo apt install openssh-server      # o: sudo dnf install openssh-server
sudo systemctl enable --now ssh      # en Fedora y RHEL el servicio se llama sshd
```

**macOS:** Ajustes del Sistema → General → Compartir → Sesión remota.

Comprueba: `ssh -V` muestra una versión y el servicio está en marcha (`Get-Service sshd` / `systemctl status ssh`).

### Variante B — puerto TLS propio, sin servidor SSH

Para un equipo donde no se puede instalar un servidor SSH. Abre el puerto TCP de entrada `18444`.

Lo más rápido: **Rol y nodos → Exportar la configuración → Abrir el puerto 18444 en el cortafuegos** (o `rcynq endpoint open-port`) y confirmar la solicitud de administrador. A mano:

**Windows** (PowerShell como administrador):

```powershell
New-NetFirewallRule -Name rcynq -DisplayName 'RCynQ' -Enabled True -Direction Inbound -Protocol TCP -Action Allow -LocalPort 18444
```

**Linux:** `sudo ufw allow 18444/tcp` o `sudo firewall-cmd --permanent --add-port=18444/tcp && sudo firewall-cmd --reload`.

El *cliente* SSH sigue haciendo falta en este equipo cuando se usa un Relay: `ssh -V`.

## Lo más rápido: invitaciones

Haz los pasos 1–3 y fija el rol de cada equipo en la ventana de configuración. Después, dos líneas de texto configuran toda la cadena.

Tras la primera configuración el asistente **Conectar un nodo** se abre solo; después está en **Rol y nodos → Conectar un nodo**. Comprueba que el equipo acepta vecinos, ofrece instalar el servidor SSH si no es así y dibuja la cadena mientras trabaja.

1. En el Relay: en el asistente **Siguiente**, luego **Crear la invitación** para el **Origin** y cópiala.
2. En el Origin: **A través de un Relay → Siguiente → Tengo una invitación**, pégala, **Unirse**. Después el asistente ofrece **Invitar a un nodo**: crea la invitación para la Workstation y cópiala.
3. En la Workstation: **A través de un Relay → Siguiente → Tengo una invitación**, pégala, **Unirse**.

Sin Relay elige **Directamente**: el Origin invita y la Workstation se une con su invitación. Cada etapa de la unión se muestra con su resultado; luego sigue con el paso 9.

Si el Relay tiene que permitir un nodo con derechos de administrador, confirma la solicitud en el Relay: la unión lo espera hasta tres minutos y después continúa sola.

Una invitación es un secreto: quien la tenga puede unirse una vez hasta que caduque (1 hora, 24 horas o 7 días). Pásala en privado. Lleva el token de enlace, así que no hay que copiar nada a mano. Línea de comandos: `rcynq invite --role Workstation`, `rcynq join <invitación>`, `rcynq invitation list`, `rcynq invitation revoke <id>`.

Los pasos 4–8 de abajo son la misma configuración con archivos, para cuando no se puede usar una invitación.

## 4. Configura el Relay

1. Inicia RCynQ. En la ventana de configuración indica el identificador del nodo (por ejemplo `relay-1`), el rol **Relay**, y guarda.
2. **Rol y nodos → Exportar la configuración.** Todas las direcciones del equipo van en el archivo; escribe además un nombre de host si al Relay se llega por un nombre o tras NAT. Exporta `relay.rcynq.json`. Los dos extremos importan este único archivo y cada uno usa la dirección que le responde.

## 5. Configura el Origin

1. Inicia RCynQ. En la ventana de configuración indica:
   - el identificador del nodo, por ejemplo `origin-1`;
   - el rol **Origin**;
   - la carpeta del repositorio Git (la que contiene `.git`);
   - **Cómo se conectan los vecinos a este nodo** — *A través del servidor SSH de este equipo* (variante A) o *Sin servidor SSH: puerto propio con TLS* (variante B).
2. Copia el **token de enlace compartido** generado. La Workstation necesita el mismo.
3. Guarda.
4. **Rol y nodos → Exportar la configuración.** La clave se crea sola si el equipo no tiene ninguna. Exporta `origin.rcynq.json`.

El repositorio se llama como su carpeta. Ese es el nombre que verá la Workstation.

## 6. Configura la Workstation

1. Inicia RCynQ. En la ventana de configuración indica:
   - el identificador del nodo, por ejemplo `workstation-1`;
   - el rol **Workstation**;
   - una carpeta para la copia de trabajo. Una carpeta vacía sirve: el primer Pull la llena;
   - el **token de enlace compartido** copiado del Origin;
   - **Cómo se conectan los vecinos a este nodo** — variante A o B como en el paso 3.
2. Guarda.
3. **Rol y nodos → Exportar la configuración.** Exporta `workstation.rcynq.json`.

## 7. Intercambia los archivos de nodo

En cada equipo: **Rol y nodos → Importar una configuración**, en cualquier orden. Tras cada importación RCynQ ejecuta la comprobación y dice si el enlace funciona.

| En | Importar |
|---|---|
| Workstation | `relay.rcynq.json` y `origin.rcynq.json` |
| Origin | `relay.rcynq.json` y `workstation.rcynq.json` |
| Relay | `workstation.rcynq.json` y `origin.rcynq.json` |

Sin Relay: la Workstation importa `origin.rcynq.json` y el Origin importa `workstation.rcynq.json`.

Los archivos no contienen claves privadas. Pásalos por un canal de confianza.

## 8. Permite las conexiones

Tras cada importación RCynQ ofrece permitir la clave del vecino.

- **Variante A:** confirma. En Windows confirma también la petición de administrador. La clave solo puede reenviar puertos a lo largo de la cadena y no puede ejecutar comandos.
- **Variante B:** no hay nada que hacer; no hay servidor SSH que configurar.

Si lo rechazaste, pulsa **Rol y nodos → Permitir conexiones de nodos**.

## 9. Comprueba y haz Pull

1. En la Workstation y el Origin: **Diagnóstico → Ejecutar comprobación**. Corrige lo que salga en rojo; cada comprobación fallida dice cómo.
2. En la Workstation: **Ramas → Pull desde Origin**. La carpeta contiene ahora el proyecto.
3. Edita un archivo, abre **Sincronización** y pulsa **Enviar cambios**. El archivo aparece en el Origin.

A partir de ahora: **Pull** para obtener commits nuevos, **Enviar cambios** para entregar tus ediciones. Los cambios hechos en el Origin se envían desde allí de la misma forma.

**Mirar antes de enviar.** Un doble clic en un archivo modificado muestra sus cambios frente a la versión que tiene el otro nodo: el Origin en una Workstation, la Workstation en un Origin. Para enviar solo una parte de los cambios de un archivo, elígelos: en la ventana **Cambios en …** marca los cambios que van, o usa **Elegir cambios** en el menú del archivo. Ese archivo se marca como **solo lo elegido** y solo van los cambios elegidos; el resto se queda y va con un parche posterior. **Elegir todos los cambios** en el mismo menú deshace la elección. Con las casillas activadas, la casilla de un archivo sigue a sus cambios: la ventana de un archivo excluido se abre sin ningún cambio marcado, marcar uno vuelve a incluir el archivo y desmarcarlos todos lo deja fuera. Un doble clic solo abre la ventana y deja la casilla como estaba. Mientras RCynQ trabaja con un archivo (su ventana de cambios, una herramienta de fusión, una reversión), su fila muestra un anillo giratorio y las acciones que cambian el archivo esperan a que termine. Una elección hecha sobre una versión que el otro nodo ya no tiene (tras un Pull o un parche recibido) se restablece, y RCynQ lo avisa. **Ajustes → Ver los cambios** muestra los cambios en la herramienta de fusión: allí la versión del otro nodo está a la izquierda, y los cambios que no deben ir se deshacen en el panel derecho antes de guardar y cerrar la herramienta. Guardar un archivo de parche y `rcynq patch send` siguen la misma elección.

**Revertir un archivo.** En una Workstation cuyo árbol de trabajo es un repositorio Git, **Revertir todos los cambios** al final del menú de un archivo, tras un aviso, revierte sus cambios en el árbol de trabajo: el archivo se restaura desde el índice de Git, así que los cambios preparados para commit se quedan, y un archivo nuevo que Git no sigue se elimina. Esto no se puede deshacer. Un Origin no lo ofrece: su repositorio solo cambia con parches.

**Cambiar de rama.** En una Workstation, **Ramas → Cambiar a** lista todas las ramas locales y todas las ramas obtenidas de Origin; escribir parte de un nombre acota la lista, e Intro toma la primera coincidencia. El botón de filtro junto a la búsqueda la acota por estado: **Presencia** (obtenida, es decir, en este equipo, o no obtenida) y **Ubicación** (en Origin o solo local); una marca se aplica al instante, una sección sin nada marcado no reduce la lista y **Restablecer** quita el filtro. El color y la nota junto al nombre dicen su estado: verde, obtenida de Origin (aquí y en Origin, con `↑`/`↓` cuando difieren); azul, en Origin y aún no obtenida (al elegirla se crea la rama local, que sigue a Origin); gris, solo en este equipo. Solo cambia este equipo: Origin se queda en su rama, y un aviso bajo la rama actual indica cuándo Origin tiene activa otra rama, porque los cambios que envíes van ahí. Cuando el árbol de trabajo tiene cambios, RCynQ pregunta: **Llevar los cambios** (Git se niega si chocan con la otra rama, y no cambia nada) o **Guardar en un patch y cambiar** (los cambios van antes a un archivo `.patch` que eliges; justo después del cambio RCynQ ofrece restaurarlos desde ese archivo, y si no encajan con los archivos de la nueva rama, Git se niega, no cambia nada y el archivo queda para **Aplicar patch**, entero o en parte). No se descarta nada: los commits que Origin no tiene se quedan en su rama, y no se abandona un HEAD separado cuyos commits no están en ninguna rama. Línea de comandos: `rcynq git branches`, `rcynq git switch <rama> [--carry | --save-patch <archivo> [--force]]`.

## 10. Más repositorios

1. En el Origin: **Ramas → Añadir un repositorio** y elige la carpeta de otro repositorio Git.
2. En cualquiera de los nodos elige el repositorio en la lista de la parte superior de la ventana. El nodo cambia sin reiniciarse.
3. En la Workstation, un repositorio que aún no está en el equipo pide una carpeta y después se descarga solo.
4. El otro nodo muestra un aviso: **Cambiar también** o **Quedarse**. Los cambios solo se intercambian mientras ambos nodos trabajan con el mismo repositorio.

Línea de comandos: `rcynq repo list`, `rcynq repo add <name> <path>`, `rcynq repo use <name>`, `rcynq repo remove <name>`.

Quitar un repositorio de la lista nunca borra su carpeta ni sus archivos.

## 11. Rutas de reserva y varios Relay

Cuando ya hay en la cadena un nodo de ese rol, una importación no cambia nada en silencio: pregunta qué es el archivo.

| Qué se importa | Opciones |
|---|---|
| El mismo nodo en otra dirección | **Otra ruta hacia el mismo nodo** — la dirección se añade a las rutas del nodo. **Sustitución** — la nueva dirección ocupa el lugar de la que está en uso |
| Otro Relay | **Un nodo más** — el Relay entra en la cadena antes del extremo. **Sustitución** — ocupa el lugar del Relay elegido |
| Otro extremo | Solo **Sustitución**: una cadena termina en un nodo |

Un nodo sustituido se olvida junto con sus claves. Tras una sustitución pulsa **Permitir conexiones de nodos** para que su clave pierda el acceso.

**Una ruta de reserva.** Ejemplo: dos equipos están unidos por un túnel AmneziaWG sobre UDP y, junto a él, funciona un túnel sobre TCP.

1. En el vecino exporta otra vez la configuración eligiendo la dirección del segundo túnel.
2. Importa el archivo y elige **Otra ruta hacia el mismo nodo**.
3. Bajo el nodo, en **Nodos de la cadena**, aparecen sus rutas con su estado y su latencia.

La **elección automática** está activada por defecto: se usa la ruta preferida que responde y, entre iguales, la más rápida. Cuando una ruta deja de responder, el tráfico pasa a la siguiente; cuando la mejor vuelve a responder, el nodo regresa a ella. Las flechas cambian la prioridad (la menor es la preferida). La marca junto a una ruta la fija a mano hasta que vuelvas a la elección automática.

Si el camino pasa por un Relay, importa también allí la segunda dirección: un Relay solo reenvía a direcciones que conoce.

**Una cadena de dos Relay** (`Workstation → Relay 1 → Relay 2 → Origin`).

1. En la Workstation y el Origin importa ambos Relay; para el segundo elige **Un nodo más**. El orden es el orden de importación, contado desde este nodo.
2. En cada Relay importa el Relay vecino y ambos extremos.
3. En cada nodo pulsa **Permitir conexiones de nodos**.

Línea de comandos: `rcynq import <file> --as route|replace|hop [--link <link>]`. Sin `--as`, una importación así no cambia nada y muestra las opciones.

En `syncbridge.json`, las direcciones de reserva de un enlace se indican en `Routes` (`Host`, `Name` opcional, `SshPort`, `SshUser`, `Priority`); la prioridad de la dirección del propio enlace es `RoutePriority`.

## 12. Commits preparados en la Workstation

Cuando preparas una rama en la Workstation (cherry-picks, fusiones para una versión), sus commits pueden llegar al Origin tal cual: los mismos hashes, autores y orden, en la rama local del Origin y listos para que hagas push desde allí. RCynQ nunca hace push por sí mismo.

1. En el Origin: **Ajustes → Commits de la Workstation → Aceptar commits de la Workstation**. Está desactivado por defecto; mientras lo esté, el Origin rechaza los commits.
2. En la Workstation, la rama debe existir en el Origin y partir justo de su último commit: haz primero un **Pull**.
3. **Sincronización → Commits por enviar** muestra los commits que el Origin no tiene, los más recientes arriba. Marca el más reciente que quieras enviar; todos los anteriores se marcan con él.
4. Pulsa **Enviar commits**. El Origin avanza la misma rama y la lista se vacía.

Si el árbol de trabajo del Origin tiene cambios, los commits esperan allí: ocúpate de los cambios (guárdalos con stash o descártalos) y pulsa **Aplicar** en el Origin, o **Rechazar**. Hasta entonces el Origin rechaza los parches de archivos. Los commits construidos sobre otro commit, o para otra rama distinta de la activa en el Origin, se rechazan en el acto.

**Deshacer commits** deshace los commits sin enviar más recientes, como `git reset`: Soft deja sus cambios en el índice, Mixed en el árbol de trabajo y Hard los descarta. Solo funciona si el árbol de trabajo no tiene cambios.

Línea de comandos: `rcynq commits list`, `rcynq commits send [--up-to <hash>]`, `rcynq commits reset --to <hash> --mode Soft|Mixed|Hard`, en el Origin `rcynq commits apply <id>` y `rcynq commits decline <id>`. En `syncbridge.json` el interruptor es `AcceptCommits`.

## 13. Archivos de parche

Los cambios no tienen por qué enviarse enseguida. Un archivo `.patch` corriente los guarda para más tarde, en la Workstation y en el Origin.

1. **Sincronización → Guardar patch** escribe todos los archivos cambiados en un archivo de parche, o solo los marcados en el modo de selección. `git apply` también entiende ese archivo.
2. Con **Conservar los cambios en la rama de trabajo** desactivado, los cambios guardados salen del árbol de trabajo en cuanto se escribe el archivo.
3. **Ramas → Aplicar patch** devuelve un parche: elige sus archivos en una lista plana o en un árbol y pulsa **Aplicar**. Nada pasa al índice ni a un commit: el resultado aparece como cambios locales corrientes.

Un parche encaja entero o no cambia nada, y RCynQ dice por qué. Un archivo de parche no llega por sí solo al otro nodo: aplícalo y envía los cambios como siempre.

Línea de comandos: `rcynq patch save <file> [--path <file>]... [--discard] [--force]`, `rcynq patch files <file>`, `rcynq patch apply <file> [--path <file>]...`.

## 14. Conflictos y herramienta de fusión

Cuando un parche entrante se encuentra con cambios locales en los mismos archivos, RCynQ los muestra archivo por archivo y pregunta qué hacer: **Conservar los cambios locales**, **Aplicar lo entrante sobre lo local** (se hace copia de seguridad de los archivos reemplazados), **Usar Git** (una fusión a tres bandas) o resolver el conflicto en una herramienta de fusión.

1. **Ajustes → Herramienta de fusión** elige la herramienta: RCynQ encuentra las conocidas en el equipo, y **Otra herramienta…** describe cualquier otra por su programa y sus argumentos.
2. En la ventana del conflicto elige resolverlo en la herramienta. Los cambios en lugares distintos se fusionan solos; los archivos cuyas ediciones chocan se abren uno por uno. Fusiona el archivo, guárdalo y cierra la herramienta.

No se escribe nada hasta que todos los archivos estén fusionados.

Línea de comandos: `rcynq patch list`, `rcynq patch resolve <id> --policy KeepLocal|ApplyIncomingOverLocal|UseGit`; una herramienta de fusión solo se usa desde la aplicación.

## 15. Cerrar la ventana, cambiar el rol, empezar de nuevo

**Cerrar la ventana.** En Windows y macOS, cerrar la ventana solo la oculta: el nodo sigue funcionando, y el icono de RCynQ en el área de notificación (en la barra de menús en macOS) devuelve la ventana. **Salir** en el menú del icono cierra RCynQ junto con su servicio. Volver a iniciar RCynQ mientras funciona muestra la misma ventana. **Ajustes → Ventana** lo desactiva. En Linux está desactivado hasta que lo active: el icono solo aparece en un escritorio que muestre iconos de bandeja (en GNOME, con la extensión AppIndicator).

**Cambiar el rol.** **Rol y nodos → Rol del nodo** cambia el rol y la ruta del nodo; el servicio se reinicia con ellos. Con dos o más perfiles de Workstation el rol no se puede cambiar: elimine antes los perfiles sobrantes.

**Empezar de nuevo.** **Ajustes → Zona de peligro → Eliminar datos del nodo…** elimina la configuración, las claves, la base de datos, los parches, el historial y los registros del nodo, y sus líneas en `authorized_keys`, en cuanto escriba el identificador del nodo. Se conservan los repositorios, los ajustes de la aplicación, el servidor SSH y la regla del cortafuegos. Después se abre la configuración inicial, donde se puede elegir cualquier rol. Los vecinos siguen conociendo el nodo antiguo: elimine allí su enlace y vuelva a conectar.

Línea de comandos, con RCynQ cerrado: `rcynq node reset`. Muestra qué se elimina y qué se conserva, y pide el identificador del nodo; `--confirm <node-id>` lo da por adelantado, para scripts.

## 16. Varios trabajos: perfiles de Workstation

Una Workstation puede trabajar para varios trabajos, cada uno con su propio Origin. Las tarjetas de la parte superior de **Resumen** son los perfiles; el activo está bordeado en su color.

- **Nuevo perfil:** la tarjeta **+**. Dele un nombre y un color. RCynQ cambia a él y abre su configuración inicial: el rol sigue siendo Workstation, y el identificador de nodo propuesto termina con el identificador del perfil, para que los Origin distingan los perfiles. Después conéctelo como en las secciones 3–6 o con una invitación. Hasta terminar la configuración, el botón de arriba a la izquierda vuelve al perfil anterior.
- **Cambiar:** haga clic en una tarjeta. RCynQ espera a que termine un envío, una recepción o un Pull, detiene el servicio del perfil activo e inicia el del otro. Solo funciona el perfil activo; un perfil en reposo no pierde nada, porque la Workstation consulta ella misma a su Origin.
- **Editar:** clic derecho en una tarjeta → **Editar**: nombre y color.
- **Eliminar:** clic derecho en una tarjeta → **Eliminar** y escriba el nombre del perfil. Se eliminan sus enlaces, la lista de repositorios, las claves, la base de datos y sus líneas en `authorized_keys`, salvo las que otro perfil aún necesita; las copias de trabajo se quedan. No se puede eliminar el perfil activo ni el único. El Origin y los Relay del perfil siguen conociendo su clave: quítelo también allí.
- **Rol:** con dos o más perfiles el rol no se puede cambiar.
- **Línea de comandos:** `rcynq` trabaja con el perfil activo; `--profile <nombre o id>` elige otro, por ejemplo `rcynq status --profile Trabajo`. `rcynq node reset --profile <nombre>` elimina un perfil inactivo con su nodo. `--profile` no se puede combinar con `--config` ni con `RCYNQ_CONFIG`.
- **Las invitaciones** llegan a un perfil solo mientras está activo.

## Actualizar desde una versión anterior

Las versiones anteriores llamaban a los roles Source, Mediator y Dest. Ahora son Workstation, Relay y Origin.

1. Actualiza **todos** los nodos a la vez: las versiones antiguas y nuevas no se entienden.
2. Inicia cada nodo. Su configuración se convierte sola; el archivo anterior se conserva como `syncbridge.json.bak`. Pasa al perfil «Principal»; sus datos se quedan donde están. Las rutas relativas que contiene se reescriben para que nombren los mismos archivos; si ya existe `syncbridge.json.bak`, la copia se llama `syncbridge.json.1.bak`.
3. En los nodos con servidor SSH pulsa una vez **Rol y nodos → Permitir conexiones de nodos**. Reescribe las líneas de claves antiguas, que permitían más de lo necesario ahora.

## Si algo no funciona

| Síntoma | Comprueba |
|---|---|
| Un enlace está desconectado | Ejecuta el **Diagnóstico** en ese nodo. Desde el vecino: `Test-NetConnection <dirección> -Port 22` (Windows) o `nc -vz <dirección> 22`. Para la variante B usa el puerto `18444`. |
| «El token de enlace falta o no es válido» | El token de enlace compartido difiere entre la Workstation y el Origin. Cópialo otra vez en la pestaña **Rol y nodos**. |
| Falta la clave de un nodo | Exporta otra vez su archivo marcando **Incluir la clave SSH pública del nodo** e impórtalo. |
| «trabaja con el repositorio … y el parche es para …» | Los nodos trabajan con repositorios distintos. Cambia uno de ellos. |
| Pull se niega por cambios locales | Los archivos indicados se editaron y no se enviaron. Envíalos primero o deshaz las ediciones. |
| La dirección de un nodo cambió | Exporta su archivo con la nueva dirección, impórtalo en los vecinos y pulsa **Permitir conexiones de nodos**. |

Los registros están en la pestaña **Registros** y en `data/logs`.
