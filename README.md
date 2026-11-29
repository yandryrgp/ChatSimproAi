# Simpro Nexus AI

Asistente de escritorio para trabajar con modelos de lenguaje locales, analizar documentos y consultar bases de datos desde una interfaz conversacional.

> **Estado del proyecto:** en desarrollo activo. La rama de trabajo documentada es `refactor/project-structure`. El nombre visible de la aplicación es **Simpro Nexus AI**; los namespaces y nombres internos del código continúan siendo `ChatSimproAI`.

## Características actuales

### Chat e inferencia local
- Integración con **LM Studio** mediante endpoints compatibles con la API de OpenAI.
- Detección automática de los modelos que LM Studio expone en `/v1/models`.
- Selección automática del primer modelo devuelto por el servidor; no es necesario escribir manualmente el identificador del modelo.
- Envío de conversaciones a `/v1/chat/completions`.
- Temperatura configurable.
- Indicadores de actividad durante el procesamiento y generación.
- Posibilidad de detener una generación y regenerar la última respuesta.
- Renderizado de Markdown, bloques de código y tablas en las respuestas.

### Documentos
- Admite documentos PDF, DOCX y TXT.
- Extracción del contenido y conversión a Markdown.
- Procesamiento de varios archivos y exploración de carpetas.
- División del contenido en fragmentos para facilitar su selección y recuperación.
- Recuperación léxica de fragmentos relevantes para incorporarlos al contexto de una pregunta.
- Referencias de origen dentro del contexto, incluyendo página PDF o sección cuando está disponible.
- Gestión de documentos adjuntos desde la conversación.

**Alcance actual:** el procesamiento documental utiliza extracción, fragmentación y recuperación léxica. Todavía no implementa embeddings, una base vectorial ni persistencia de índices entre sesiones. El contenido enviado al modelo está sujeto a los límites de contexto disponibles.

### Skills
- Carga de Skills desde el directorio `Skills`.
- Contenido de instrucciones almacenado cifrado con **AES-256-GCM** en archivos `SKILL.enc`.
- Clave AES protegida mediante **Windows DPAPI**, vinculada al usuario de Windows.
- Descifrado en memoria al cargar las instrucciones; no se genera un Markdown descifrado en disco.
- Importación desde carpetas y ZIP con cifrado automático.
- Exportación de Skills a paquetes portables `.simproskills` protegidos con contraseña mediante PBKDF2-SHA256 y AES-256-GCM.
- Importación de paquetes `.simproskills` en otro equipo; cada Skill se cifra nuevamente con la clave DPAPI local.
- Transferencia de archivos auxiliares y subcarpetas que acompañan a cada Skill.
- Migración automática de Skills existentes que todavía contienen `SKILL.md` en texto plano.
- Selección de Skills relevantes para una consulta.
- Selección explícita mediante la directiva `/skill NombreDelSkill`.
- Registro de los nombres de Skills utilizados en el contexto de la respuesta.

La clave protegida se almacena en `%LOCALAPPDATA%\\SimproNexusAI\\Security\\skills.key`. Los Skills cifrados solo pueden descifrarse desde el perfil de Windows que generó la clave. Esta protección está orientada a evitar el acceso casual por usuarios normales; no impide la extracción por depuración o inspección de memoria.

#### Transferencia de Skills entre equipos

La aplicación incorpora opciones **Exportar Skills** e **Importar Skills** en la barra lateral.

- **Exportar:** genera un paquete `.simproskills` con las instrucciones y archivos auxiliares de todos los Skills instalados. La aplicación solicita una contraseña y su confirmación.
- **Protección del paquete:** deriva una clave mediante PBKDF2-SHA256 (600.000 iteraciones) y cifra el contenido con AES-256-GCM. La contraseña no se almacena en el paquete.
- **Importar:** solicita el paquete y su contraseña, verifica la autenticidad del contenido y vuelve a almacenar cada `SKILL.md` como `SKILL.enc`, protegido con una nueva clave DPAPI del equipo de destino.
- Las instrucciones se descifran en memoria durante la exportación/importación; no se crea un `SKILL.md` temporal en disco en estos procesos.
- La contraseña debe tener al menos 8 caracteres. Conserva el paquete y la contraseña en ubicaciones seguras; si pierdes la contraseña no será posible recuperar el contenido del paquete.

Este mecanismo permite trasladar Skills entre equipos y perfiles de Windows sin copiar la clave DPAPI original. La importación conserva los archivos auxiliares incluidos dentro de cada carpeta de Skill.

### Bases de datos
- Integración conversacional con fuentes **SQLite**.
- Conector inicial de **MySQL** en la rama aislada `feature/mysql-provider`; todavía requiere validación de extremo a extremo antes de integrarse en la rama principal de desarrollo.
- Descubrimiento de tablas, vistas, columnas, claves primarias y foráneas.
- Generación y ejecución de consultas SQL de lectura mediante el gestor común.
- Restricción a una única sentencia `SELECT` y controles adicionales para operaciones MySQL incompatibles con lectura.
- Límite de 100 filas y 2.000 caracteres por celda en los resultados.
- La conexión SQLite se abre en modo de solo lectura. Para MySQL se debe usar una cuenta del servidor con permisos exclusivamente `SELECT`; la validación de la aplicación no sustituye los permisos del servidor.

**Pendiente:** validar conexión, consultas, contexto de IA, informes y regresión de SQLite. SQL Server no está implementado.

### Interfaz y exportación
- Aplicación de escritorio WPF con diseño Fluent basado en WPF-UI.
- Panel lateral de navegación colapsable.
- Compositor de mensajes con soporte para adjuntar documentos y procesar carpetas.
- Acciones contextuales en las respuestas: copiar, exportar a PDF y regenerar.
- Exportación de conversaciones a PDF.
- Identidad visual y recursos gráficos propios de Simpro Nexus AI.

## Registro automático de errores

La aplicación registra excepciones globales para facilitar el diagnóstico cuando ocurre un fallo durante la ejecución:

- Excepciones no controladas en el hilo de interfaz WPF.
- Excepciones no controladas del dominio de aplicación.
- Excepciones de tareas asíncronas que no hayan sido observadas.
- Errores capturados durante el arranque de la aplicación.

Los registros se guardan automáticamente en archivos diarios dentro de la carpeta `Logs`, situada junto al ejecutable de la aplicación:

```text
SimproNexusAI/
├── SimproNexusAI.exe
└── Logs/
    └── error-AAAA-MM-DD.log
```

La ruta se construye a partir del directorio de instalación o ejecución de la aplicación (`AppContext.BaseDirectory`). Los informes no se guardan en el perfil del usuario ni en la carpeta temporal de Windows. La carpeta donde se encuentra la aplicación debe permitir escritura para que el registro funcione.

Cada informe incluye fecha y hora, contexto del fallo, versión de la aplicación, sistema operativo, versión de .NET, arquitectura, proceso, PID, mensaje de error y traza de pila.

**Nota:** el registro global captura excepciones no controladas y los errores de inicio que se envían expresamente al registrador. No puede garantizar un informe si el proceso es terminado forzosamente desde el Administrador de tareas, se apaga el equipo o se produce una pérdida de energía. Los errores que el propio código captura y gestiona internamente tampoco se registran automáticamente salvo que se envíen expresamente al registrador.

Para reportar un problema, adjunta el archivo `error-AAAA-MM-DD.log` correspondiente al día del fallo.
 
## Tecnologías

| Área | Tecnología |
|---|---|
| Plataforma | .NET 8 |
| Interfaz | WPF |
| Componentes visuales | WPF-UI 4.3.0 |
| Patrón MVVM | CommunityToolkit.Mvvm 8.4.2 |
| Contenido Markdown | WpfMarkdown |
| Inferencia | LM Studio / API compatible con OpenAI |
| Documentos DOCX | DocumentFormat.OpenXml |
| Lectura PDF | UglyToad.PdfPig |
| Exportación PDF | QuestPDF |
| Bases de datos | SQLite; MySQL (conector inicial en rama aislada) |
| Inyección de dependencias | Microsoft.Extensions.DependencyInjection |

## Requisitos

- Windows 10 o Windows 11.
- .NET 8 SDK.
- Visual Studio 2022 o posterior, con la carga de trabajo **Desarrollo de escritorio de .NET**.
- LM Studio instalado y ejecutándose en el equipo local o en un equipo accesible por red.
- Al menos un modelo cargado y disponible en el servidor de LM Studio.

## Instalación y ejecución

1. Clona el repositorio.
2. Cambia a la rama de desarrollo:
   ```bash
   git switch refactor/project-structure
   git pull origin refactor/project-structure
   ```
3. Abre `ChatSimproAI.csproj` o la solución en Visual Studio.
4. Restaura los paquetes NuGet.
5. Comprueba que LM Studio esté ejecutándose y tenga un modelo cargado.
6. Ajusta la configuración local si la dirección del servidor no es la predeterminada.
7. Compila y ejecuta el proyecto desde Visual Studio.

También puedes compilar desde una terminal de desarrollador:

```powershell
dotnet restore
dotnet build .\ChatSimproAI.csproj
dotnet run --project .\ChatSimproAI.csproj
```

## Configuración

La configuración principal está en `appsettings.json`:

```json
{
  "AI": {
    "BaseUrl": "http://127.0.0.1:1234/v1",
    "Temperature": 0.2
  },
  "DataSources": []
}
```

Para personalizar la instalación sin modificar el archivo versionado, crea `appsettings.Local.json` junto a `appsettings.json`. La aplicación combina ambos archivos y los valores locales tienen prioridad.

### Configurar LM Studio

Ejemplo para un servidor LM Studio en otro equipo de la red:

```json
{
  "AI": {
    "BaseUrl": "http://192.168.1.50:1234/v1",
    "Temperature": 0.2
  }
}
```

Sustituye la dirección por la IP y el puerto reales del servidor. La URL debe incluir `/v1`. La aplicación consulta `/models` para detectar los modelos disponibles y selecciona automáticamente el primero que devuelve LM Studio.

### Configurar una fuente SQLite

Añade una entrada a `DataSources` en `appsettings.Local.json`:

```json
{
  "DataSources": [
    {
      "Name": "Mi base de datos",
      "Provider": "SQLite",
      "ConnectionString": "Data Source=C:\\Datos\\mi-base.db",
      "IsEnabled": true,
      "ReadOnly": true
    }
  ]
}
```

Usa una ruta absoluta al archivo de base de datos. La conexión se abre en modo de solo lectura. Las consultas generadas deben ser una única sentencia `SELECT`; las operaciones de escritura, DDL, PRAGMA, comentarios y sentencias múltiples se rechazan.


### Configurar una fuente MySQL

La rama `feature/mysql-provider` incorpora el conector inicial. Copia `appsettings.Local.example.json` como `appsettings.Local.json` y sustituye los valores de ejemplo. El archivo contiene las dos fuentes (SQLite y MySQL); ambas pueden permanecer habilitadas. El asistente recibe los esquemas disponibles y selecciona la fuente mediante el `sourceId` del plan SQL, mientras que el conector se resuelve automáticamente usando `Provider`.

```json
{
  "DataSources": [
    {
      "Name": "Base local SQLite",
      "Provider": "SQLite",
      "ConnectionString": "Data Source=C:\\\\Datos\\\\mi-base.db",
      "IsEnabled": true,
      "ReadOnly": true
    },
    {
      "Name": "Servidor MySQL",
      "Provider": "MySQL",
      "ConnectionString": "Server=127.0.0.1;Port=3306;Database=nombre_bd;User ID=simpro_readonly;Password=CAMBIAR;SslMode=Preferred",
      "IsEnabled": true,
      "ReadOnly": true
    }
  ]
}
```

Sustituye servidor, puerto, base de datos y credenciales. Crea en MySQL un usuario dedicado con permisos mínimos, por ejemplo:

```sql
CREATE USER 'simpro_readonly'@'%' IDENTIFIED BY 'una-contraseña-segura';
GRANT SELECT ON nombre_bd.* TO 'simpro_readonly'@'%';
```

Restringe el host de origen del usuario siempre que sea posible, utiliza TLS cuando la conexión atraviese redes no confiables y no guardes credenciales en archivos versionados. `appsettings.Local.json` está excluido de Git. El conector deshabilita la carga local de archivos y aplica límites de tiempo de conexión y comandos.

Esta integración aún debe validarse contra una instancia MySQL real antes de considerarse lista para producción.

**Importante:** no incluyas contraseñas, credenciales ni cadenas de conexión sensibles en archivos versionados. Mantén la configuración específica de cada equipo en `appsettings.Local.json`.

## Organización del código

La solución mantiene una separación por responsabilidades:

- `Application/`: contratos y casos de uso de la aplicación.
- `Core/`: modelos y abstracciones centrales.
- `Infrastructure/`: integración con LM Studio, bases de datos, documentos y Skills.
- `Presentation/`: ventanas, diálogos, estado de presentación y ViewModels.
- `Configuration/`: carga, combinación y validación de configuración.
- `Skills/`: Skills disponibles para el asistente.

Los nombres internos del proyecto, namespaces y ensamblado conservan la denominación `ChatSimproAI`, aunque el producto se presenta al usuario como **Simpro Nexus AI**.

## Limitaciones y trabajo pendiente

- No se implementa todavía RAG vectorial con embeddings ni almacenamiento persistente de índices.
- La recuperación documental actual es léxica y depende de los fragmentos disponibles en la sesión.
- El conector MySQL está en fase inicial en `feature/mysql-provider` y requiere validación integral; SQL Server no está implementado.
- La selección automática utiliza el primer modelo devuelto por LM Studio; no administra la descarga ni la carga de modelos.
- La aplicación requiere que LM Studio esté disponible para generar respuestas.
- Los cambios recientes de interfaz y configuración deben validarse mediante compilación y ejecución en el entorno de desarrollo.

## Estado de desarrollo

El desarrollo activo continúa en la rama `refactor/project-structure`. No se debe asumir que los cambios de esta rama están integrados en `main`.

---

**Simpro Nexus AI** · Impulsado por LM Studio
