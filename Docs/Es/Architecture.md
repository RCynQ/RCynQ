# Arquitectura de RCynQ

[English](../En/Architecture.md) · [Deutsch](../De/Architecture.md) · **Español** · [Français](../Fr/Architecture.md) · [Português](../Pt/Architecture.md) · [Русский](../Ru/Architecture.md)

## Nodos

Un mismo programa cumple tres roles; el rol se elige en la configuración.

| Rol | Qué es | Qué hace |
|---|---|---|
| **Workstation** | El equipo en el que trabajas | Guarda las copias de trabajo, obtiene ramas, envía y recibe parches |
| **Origin** | El equipo con los repositorios privados | Ofrece sus repositorios, recibe y envía parches |
| **Relay** | Un equipo al que llegan ambos extremos | Reenvía conexiones SSH. No tiene repositorio ni ve contenido |

Una cadena es `Workstation → Relay(s) → Origin`. Sin Relay, los dos extremos se conectan directamente.

**Perfiles de Workstation.** Una Workstation puede servir a varios trabajos, cada uno con su propio Origin, sus Relay, rutas, repositorios, claves e historial. Un perfil es una configuración de nodo con su propia carpeta de datos. Solo funciona el perfil activo: el cambio detiene el servicio de un perfil y lo inicia con la configuración del otro. El rol pertenece al programa: con dos o más perfiles sigue siendo Workstation. La línea de comandos trabaja con el perfil activo, `--profile <nombre o id>` elige otro, y un `--config` explícito o `RCYNQ_CONFIG` desactiva los perfiles.

## Regla: el repositorio del Origin solo se lee

- RCynQ nunca hace push ni crea en un repositorio Git de un Origin commits, remotes, ajustes o referencias propios, ni actualiza su índice (Git se ejecuta con `GIT_OPTIONAL_LOCKS=0`).
- El árbol de trabajo y la rama activa del Origin solo cambian por lo que envió el usuario: los archivos de un parche o, si el Origin acepta commits, los propios commits del usuario, hasta los que la rama avanza (fast-forward). El reflog de la rama guarda ese avance, así que Git lo deshace sin más.
- Guardar, aplicar o quitar un archivo patch en el Origin es una acción propia del usuario en ese nodo: solo cambia archivos del árbol de trabajo. El patch se construye en un índice y un directorio de objetos privados, de modo que no se escribe nada bajo `.git`, y lo que se preparó allí a mano sigue preparado.
- Todo lo que guarda el Origin (la lista de repositorios, la base de sincronización, el historial, las copias de seguridad, los commits que esperan a aplicarse) está en `syncbridge.json` y en la carpeta de datos del nodo.
- El mantenimiento de Git (crear el repositorio en una carpeta vacía, el remote `rcynq`, `refs/remotes/rcynq/*`, el avance rápido en Pull) ocurre solo en la copia de trabajo de la Workstation.

Unas pruebas de extremo a extremo comparan cada archivo bajo `.git` antes y después de registrar, cambiar, servir e inspeccionar un repositorio, y antes y después de una entrega de commits que se rechaza o tiene que esperar.

## Canales

Ambos canales usan la misma conexión y la misma autorización.

**Canal Git (Origin → Workstation).** La Workstation indica un repositorio y los commits que ya tiene. El Origin responde con un paquete Git incremental. La Workstation lo descarga en `refs/remotes/rcynq/*` y avanza rápidamente. Nunca se hace push de nada. Después, el Origin enumera todas sus ramas y `refs/remotes/rcynq/*` se ajusta a esa lista: un paquete solo lleva ramas con commits nuevos, así que una rama creada en un commit que la Workstation ya tiene, una rama movida hacia atrás y una rama eliminada llegan por esta vía. Un Pull hace que la rama actual siga a `rcynq/<rama>`, para que Git la compare con el Origin y no con un remote que este equipo no alcanza.

**Cambiar de rama (Workstation).** La pestaña «Ramas» lista `refs/heads/*` y `refs/remotes/rcynq/*` por nombre: obtenida de Origin (existen las dos), aún no obtenida (solo `rcynq/<nombre>`; un cambio crea ahí la rama local y hace que siga a `rcynq/<nombre>`) y solo local. Un cambio ejecuta `git switch` en la copia de trabajo de la Workstation con el bloqueo del árbol de trabajo, y la base de sincronización sigue a la nueva rama. Los cambios sin commit solo se llevan cuando el usuario lo pide (un `git switch` simple, que prefiere negarse a sobrescribir) o se guardan antes: su parche contra `HEAD` se escribe en el archivo que eligió el usuario, se quita aplicándolo al revés y se repone si Git rechaza después el cambio. Tras un cambio con cambios guardados, la interfaz ofrece aplicar ese mismo parche en la nueva rama; Git lo aplica entero o nada, así que los cambios que no encajan se quedan en el archivo. Nunca se abandona un `HEAD` separado cuyos commits no tiene ninguna rama, rama remota de seguimiento ni etiqueta. Tras cada Fetch la Workstation anota la rama activa en el Origin como `refs/remotes/rcynq/HEAD`, igual que `origin/HEAD`; la pestaña avisa cuando la rama actual es otra, porque un parche llega a la rama activa en el Origin. Al Origin no se le pregunta ni se le toca. El cambio responde en cuanto Git termina; la base de sincronización sigue al nuevo commit en segundo plano.

**Canal de parches (en ambos sentidos).** Un parche es la diferencia entre el árbol de trabajo y la *base de sincronización*, es decir, lo que se sabe que tiene el otro nodo. La base de sincronización se construye automáticamente a partir del commit de Git que comparten ambos nodos, más los archivos ya intercambiados. Entrega: un manifiesto firmado, después cada archivo por su SHA-256 y después un commit que lo aplica todo o nada. Un conflicto se resuelve conservando el archivo local, tomando el entrante (con copia de seguridad), con una fusión de Git a tres bandas o en una herramienta de fusión externa elegida en los ajustes (VS Code, Visual Studio, los IDE de JetBrains, KDiff3, Meld, WinMerge, Beyond Compare, P4Merge, TortoiseGitMerge o cualquier otra descrita por su línea de comandos). Con una herramienta de fusión, Git fusiona por sí mismo los cambios en lugares distintos, los archivos cuyas ediciones chocan se abren en la herramienta uno a uno y no se escribe nada hasta fusionar todos los archivos; una fusión hecha sobre un archivo local que cambió entretanto se rechaza. Cuando cambia el commit compartido (un Pull, un commit en el Origin, un cambio de rama), solo se vuelven a escribir en la base de sincronización los archivos en los que difieren los dos commits y los archivos intercambiados; un `.gitattributes` modificado la exporta entera.

**Diff y una parte de los cambios.** El diff de un archivo modificado lo compara con su copia en la base de sincronización, así que solo necesita esos dos archivos: ni Git, ni red, ni recorrer el árbol de trabajo. RCynQ lo calcula por sí mismo (el algoritmo de Myers, línea a línea, `\r\n` y `\n` por igual) y lo muestra en su propia ventana o en la herramienta de fusión de los ajustes, que recibe una copia de solo lectura del archivo de la base. Para enviar una parte de los cambios, el usuario los elige; el nodo guarda la versión resultante (el archivo de la base con solo los cambios elegidos, cada línea con su propio final) en su base de datos junto con los hashes del archivo de la base y del archivo de trabajo sobre los que se hizo. Un parche lleva entonces esa versión en lugar del archivo de trabajo, y tras la entrega pasa a ser la base de sincronización, de modo que el resto de los cambios sigue pendiente. El árbol de trabajo nunca se toca. Una elección hecha sobre un archivo de la base que ha cambiado desde entonces se descarta y se avisa, porque enviarla desharía en el otro nodo lo que recibió entretanto.

**Vigilancia del árbol de trabajo (Workstation y Origin).** El servicio vigila el árbol de trabajo mediante las notificaciones del sistema operativo y lo vuelve a mirar alrededor de un segundo después del último cambio; una serie larga de cambios (una compilación) se mira a más tardar diez segundos después de empezar. Los cambios de archivos ignorados y de los archivos internos de Git no cuentan; un commit, un checkout o un fetch sí, a través de `HEAD` y las refs. Cuando una pasada termina, se avisa a los clientes y estos leen su resultado sin pedir otra, así que la lista de archivos modificados sigue a las ediciones sin tener que pulsar **Actualizar**. Con una base de sincronización de Git, una pasada pregunta a Git una sola vez qué archivos difieren del commit y lee solo esos archivos en ambos lados, no los árboles enteros. La vigilancia solo lee, así que el repositorio de una Origin queda como está. Un árbol que no se puede vigilar (en Linux: el límite de vigilancias de inotify) se anota en el registro, y sus cambios se ven cuando se pide el estado.

**Revertir un archivo.** Solo una Workstation revierte, y solo cuando el usuario lo confirma: el servicio restaura el archivo desde el índice de Git (`git checkout -- <path>`), así que los cambios preparados se quedan, y elimina un archivo solo cuando el propio Git lo lista como no seguido; un archivo ignorado o una ruta que Git no conoce se rechaza. Mientras tanto se mantiene el bloqueo del árbol de trabajo, y la elección de cambios del archivo se olvida con ellos.

**Archivos patch (Workstation y Origin).** El botón **Guardar patch** de la pestaña Sincronización, o `rcynq patch save <file>`, escribe los archivos cambiados en un archivo `.patch` corriente que `git apply` entiende: los archivos marcados en el modo de selección; si no, todos. El patch se construye contra el commit con el que compara la pestaña. Con **Conservar los cambios en la rama de trabajo** desactivado, o con `--discard`, los cambios se quitan aplicando ese mismo archivo al revés, y solo después de escribirlo: las ediciones posteriores en otros lugares se conservan, y en una Workstation los archivos también salen del índice. **Aplicar patch** en la pestaña Ramas, o `rcynq patch apply <file>`, lleva un patch al árbol de trabajo: el usuario elige sus archivos en una lista plana o un árbol (`rcynq patch files <file>` los lista, `--path` los elige), no se prepara ni se confirma nada, y el resultado aparece como cambios locales corrientes. Un patch o encaja entero o no cambia nada, y el motivo se explica al usuario. Git rechaza las rutas que salen del árbol de trabajo y las que entran en `.git`. En la aplicación los bytes viajan por la API, así que ninguna ruta del cliente llega al servicio, y cada uso deja una nota con el SHA-256 del archivo en el registro del servicio; el comando `rcynq` hace el mismo trabajo en su propio proceso sobre los archivos del nodo. Un archivo patch no llega por sí solo al otro nodo: se envía como cualquier otro cambio.

**Entrega de commits (Workstation → Origin).** Los commits preparados en la Workstation (cherry-picks, fusiones) llegan al Origin tal cual: los mismos hashes, autores y orden. La Workstation envía un bloque de sus commits sin enviar que empieza por el más antiguo, como un paquete Git con un sobre firmado; lo lleva la sesión del parche. El Origin lo acepta solo si el usuario activó **Aceptar commits de la Workstation**, solo para la rama activa y solo si su `HEAD` es el commit sobre el que se construyó el bloque; si no, lo rechaza en el acto. Los objetos se desempaquetan en una cuarentena en la carpeta de datos del nodo y se comparan con la lista firmada (la cadena de primeros padres, cada ruta que toca un commit); solo entonces se mueven los packs a `.git` y la rama avanza. Si el avance falla, los packs se vuelven a sacar. Mientras el árbol de trabajo del Origin tenga cambios, los commits esperan: el usuario los aplica o rechaza allí, y entretanto se rechazan los parches de archivos. Después de aplicarlos, un Fetch pone la Workstation al día con el Origin. Mientras una rama parte justo del commit del Origin, sus commits no son cambios por enviar: el canal de parches ofrece solo lo que no está confirmado, siempre frente a la versión que tiene el Origin. Una Workstation deshace commits sin enviar (Soft, Mixed, Hard) solo si su árbol de trabajo no tiene cambios.

## Cómo acepta conexiones un nodo

| Modo | Camino | El par se verifica por |
|---|---|---|
| Servidor SSH | `ssh -L` hacia el puerto loopback del nodo, a través de los Relay como hosts de salto | Clave de host SSH fijada; a un vecino añadido sin huella se le da confianza en la primera conexión |
| Puerto TLS propio (por defecto `18444`) | Directamente al puerto, o por un reenvío SSH que termina en el último Relay | Huella del certificado fijada |

Un Relay usa siempre su servidor SSH. Las claves de `authorized_keys` solo pueden reenviar puertos y no pueden ejecutar comandos: en un extremo, hacia su puerto local de RCynQ; en un Relay, hacia los siguientes nodos del camino. Solo recibe una línea un nodo al que lleva un enlace. Quitar un nodo de la lista lo olvida junto con sus claves (sus parches ya no se aceptan) y saca su línea de `authorized_keys`, con derechos de administrador cuando el archivo los requiere; en un Relay los demás nodos pierden también el camino hacia él. Para volver a conectarlo, se importa de nuevo su archivo o se une con una invitación.

La API local de un nodo escucha solo en loopback (por defecto `18443`) y exige un token guardado en la carpeta de datos.

## Rutas hacia un nodo

Un nodo puede ser accesible en varias direcciones: por ejemplo, a través de un túnel sobre UDP y de un segundo túnel sobre TCP. Cada una de esas direcciones es una *ruta* del enlace. Las claves y las huellas del nodo son las mismas para todas las rutas; solo cambia la dirección.

- **Almacenamiento.** Las rutas se guardan en el enlace. La dirección del nodo en el enlace es siempre la de la ruta en uso, así que los parches, el canal Git, el ping y el diagnóstico toman la ruta elegida sin saber nada de rutas.
- **Comprobación.** Cada 15 segundos, y de inmediato tras un ping fallido, el nodo comprueba cada ruta. Un vecino se comprueba con una conexión TCP. Un nodo tras varios Relay se comprueba con un reenvío SSH que termina en la dirección de la ruta: el banner de un servidor SSH o un saludo TLS cuentan como respuesta.
- **Elección.** Gana la ruta que responde con la prioridad más baja; entre iguales, la más rápida, si es claramente más rápida que la ruta en uso. Cuando una ruta mejor vuelve a responder, el nodo regresa a ella. Mientras ninguna responde, el nodo se queda donde está.
- **Elección manual.** Una ruta fijada se usa responda o no, hasta que la elección se devuelva al nodo.

Un enlace con una sola dirección no tiene rutas: ni se comprueba ni se cambia, y el nodo funciona como antes.

El camino a través de varios Relay lo define el extremo: los enumera en orden y se los pasa él mismo a SSH. Un Relay permanece pasivo; solo deja que las claves de los extremos reenvíen hacia los nodos del rol opuesto y hacia los servidores SSH de los Relay vecinos, en cada dirección por la que los conoce.

## Invitaciones

Un nodo invita a un vecino con un ticket de un solo uso: un secreto aleatorio, del que el nodo solo guarda el SHA-256, un rol y una caducidad. La invitación lleva la tarjeta del nodo, las tarjetas de los Relays del camino, el ticket, el token de enlace para la contraparte y el ticket del Relay cuando el nodo tiene uno.

- **Por el servidor SSH.** El ticket viene con una clave Ed25519 de un solo uso. Su línea en `authorized_keys` es `restrict,expiry-time=…,command="rcynq enroll --config …"`: no ejecuta nada más que la unión y el servidor la rechaza tras la caducidad. El nodo que se une entra con ella, a través de los Relays como saltos, y envía su tarjeta como comando; `rcynq enroll` la pasa al servicio por loopback. La línea se quita en cuanto el ticket se usa, se revoca o caduca.
- **Por el puerto TLS propio.** La unión se envía a `/peer/enroll` de ese puerto; se fija la huella del certificado de la invitación.

El nodo que invita comprueba el ticket, lo consume en un solo paso, importa la tarjeta y permite la clave. Un Relay responde a un extremo con un ticket para el extremo opuesto, que el extremo pasa en su propia invitación. La clave de host o el certificado de cada nodo se fija desde la invitación antes de enviar nada. La unión automática pasa como mucho por un Relay; en un camino más largo, cada Relay ya tiene que conocer el nodo, por un archivo o por una invitación de ese Relay.

## Seguridad del intercambio

| Protección | Mecanismo |
|---|---|
| Quién puede enviar | Token de enlace compartido y un identificador de par conocido en cada solicitud |
| Integridad y procedencia | Firma ECDSA P-256 sobre el manifiesto, incluido el nombre del repositorio |
| Repetición | Se comprueban el identificador y la antigüedad del parche; un parche se acepta una sola vez, y su registro sobrevive a cualquier limpieza mientras el parche sea lo bastante reciente para aceptarse |
| Salida de rutas | Las rutas de un parche son canónicas y deben quedar dentro del árbol de trabajo; los enlaces simbólicos se comprueban tal como los sigue el sistema de archivos, y no se escribe nada a través de un enlace ni en `.git` |
| Repositorio equivocado | Se rechaza un parche para un repositorio con el que el receptor no trabaja |
| Exposición del Origin | Un vecino solo conoce nombres de repositorios, nunca rutas; un paquete solo se sirve para un nombre registrado |
| Commits | Desactivado hasta que el usuario los permita en el Origin; la rama, la base, cada commit y el hash del paquete van firmados; los objetos quedan en cuarentena hasta comprobarse; solo un avance (fast-forward) de la rama activa |
| Unión | Ticket de un solo uso con caducidad (se guarda el hash); clave SSH de un solo uso limitada al comando de unión, con `expiry-time`; clave de host y certificado fijados desde la invitación |

## Repositorios

- El Origin mantiene un catálogo: nombre → carpeta. Un nombre tiene de 1 a 64 caracteres de `A–Z a–z 0–9 . _ -`.
- La Workstation mantiene nombre → carpeta local y solo puede añadir nombres que ofrezca el Origin.
- Cada nodo trabaja con un repositorio a la vez. Cambiar no necesita reiniciar: espera a que termine el envío, la recepción o el Pull en curso y después cambia el árbol de trabajo para todo a la vez.
- Cada ping lleva, en ambos sentidos, el nombre del repositorio con el que trabaja el nodo. Un nodo que se entera de que el otro cambió se lo dice al usuario y no lo sigue por su cuenta.
- El nodo mantiene una base de sincronización por repositorio. El historial de parches se muestra para el repositorio actual.

## Almacenamiento

```
<carpeta del programa>/
  config/
    ui-settings.json         ajustes de la aplicación: idioma, ventana, perfil activo
    profiles/<id>/
      profile.json           nombre, color y fecha de creación del perfil
      syncbridge.json        ajustes del nodo, enlaces, repositorios
  data/
    profiles/<id>/           datos de otro perfil, organizados como abajo
    rcynq.db                 SQLite: pares, enlaces, parches, historial, secretos cifrados (clave de firma)
    keys/                    clave SSH, certificado TLS, token de la API, known_hosts
    patches/  backups/       contenido de los parches y archivos sustituidos por un parche
    snapshots/               base de sincronización (una carpeta por cada repositorio adicional)
    tmp/  merges/            archivos temporales: commits en cuarentena, fusiones en curso
    logs/
```

Un archivo de configuración escrito por una versión anterior se convierte al iniciar; el original se conserva como `syncbridge.json.bak`.

El primer perfil, «Principal», conserva la carpeta de datos que usaba el nodo; los demás perfiles reciben `data/profiles/<id>`. Fuera de una instalación portátil la configuración está en la carpeta de datos de aplicación del usuario (`%APPDATA%\RCynQ` en Windows) y los datos en la local (`%LOCALAPPDATA%\RCynQ`). En el primer inicio de esta versión la configuración de una versión anterior pasa al perfil «Principal» y sus datos se quedan donde están. Sus rutas relativas se reescriben para que nombren los mismos archivos, y una copia queda junto a una copia de seguridad anterior: `syncbridge.json.bak`, o `syncbridge.json.1.bak` si ese nombre ya está ocupado. Las líneas de `authorized_keys` escritas por invitaciones de la versión anterior nombran el archivo antiguo y llegan al perfil activo. Dos procesos de RCynQ que arrancan a la vez se turnan mediante el archivo `profiles.lock` de la carpeta de configuración. Las carpetas borradas en el disco se tratan al iniciar: sin ningún perfil se crea un nuevo «Principal» y se abre su configuración inicial; si falta el perfil activo, se abre el primero que queda.

## Proyectos

| Proyecto | Propósito |
|---|---|
| `RCynQ.Core` | Contratos, configuración, registros de la API |
| `RCynQ.Localization` | Textos, un archivo JSON por idioma |
| `RCynQ.Core.Data`, `…Migrations`, `…Migrations.SQLite` | Almacenamiento SQLite y migraciones del esquema |
| `RCynQ.Git` | Comandos de Git, manifiestos, construcción de parches |
| `RCynQ.MergeTools` | Herramientas de fusión externas: el catálogo de las conocidas, su búsqueda en el equipo, su arranque |
| `RCynQ.Ssh` | Comandos SSH, reenvíos de puertos, gestión de claves y claves de host |
| `RCynQ.Transports.*` | Enlaces con los vecinos y su estado |
| `RCynQ.Sync` | Parches, base de sincronización, canal Git, repositorios, diagnóstico |
| `RCynQ.Service` | API HTTP local y eventos SignalR |
| `RCynQ.UI` | Aplicación de escritorio (Avalonia); inicia el servicio |
| `RCynQ.Cli` | Línea de comandos `rcynq` |
| `RCynQ.Dbs.SQLite.DbMigrator` | Migrador de la base de datos de consola |
| `RCynQ.Pages` | Página estática del proyecto para GitHub Pages (sin compilación) |

Las pruebas están en `Tests/<Proyecto>.Tests`; `RCynQ.Conventions.Tests` comprueba las reglas de código de `AGENTS.md`.
Cómo compilar, probar y empaquetar: [Desarrollo](Development.md).
