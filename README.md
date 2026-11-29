# Simpro Nexus AI

Asistente de escritorio WPF para consultar modelos de lenguaje y, progresivamente, fuentes de datos y documentos.

## Requisitos

- Windows 10/11
- .NET 8 SDK
- Visual Studio 2022/2026 con la carga de trabajo de desarrollo de escritorio .NET

## Ejecutar

1. Clonar el repositorio.
2. Abrir `ChatSimproAI.csproj` o la solución en Visual Studio.
3. Configurar el modelo y las conexiones localmente.
4. Restaurar paquetes y ejecutar el proyecto.

## Configuración

La aplicación carga `appsettings.json` desde el directorio de salida. Para valores propios de cada equipo, crear un archivo `appsettings.Local.json` junto al archivo principal. Este archivo local se combina con el principal y está excluido de Git.

Ejemplo de `appsettings.Local.json`:

```json
{
  "AI": {
    "BaseUrl": "http://127.0.0.1:1234/v1",
    "Model": "nombre-exacto-del-modelo",
    "Temperature": 0.2
  },
  "DataSources": [
    {
      "Name": "Base de datos local",
      "Provider": "SQLite",
      "ConnectionString": "Data Source=C:\\Datos\\mi-base.db",
      "IsEnabled": true,
      "ReadOnly": true
    }
  ]
}
```

- `AI.BaseUrl`: URL base compatible con la API OpenAI, incluido el segmento `/v1`.
- `AI.Model`: identificador exacto del modelo; si se deja vacío, se selecciona el primer modelo cargado en LM Studio.
- `AI.Temperature`: temperatura entre 0 y 2.
- `DataSources`: fuentes configurables. El conector implementado actualmente es SQLite.

No guardar contraseñas ni cadenas de conexión sensibles en el repositorio. Mantenerlas en el archivo local o en un almacén seguro.

## Organización

- `Application`: contratos y casos de uso.
- `Core`: modelos y contratos centrales.
- `Infrastructure`: integración con IA, bases de datos, documentos y Skills.
- `Presentation`: ventanas, diálogos, estado observable, modelos de presentación y ViewModels.
- `Configuration`: lectura, combinación y validación de configuración.

## Estado funcional

- Chat mediante API compatible con OpenAI/LM Studio.
- Lectura de documentos PDF, DOCX y TXT, con extracción de tablas DOCX y separación de páginas PDF.
- Fragmentación de documentos y recuperación léxica de fragmentos relevantes para cada pregunta (primera etapa de RAG; todavía sin embeddings vectoriales ni persistencia del índice).
- Importación y activación de Skills.
- Descubrimiento de esquema SQLite.
- La selección de documentos está desacoplada del ViewModel mediante `IDocumentPicker`.
- El envío completo de documentos al modelo es contexto directo limitado; todavía no constituye un pipeline RAG con indexación y recuperación vectorial.
- MySQL y SQL Server están contemplados en el diseño, pero sus conectores todavía no están implementados.
- GitHub Actions compila el proyecto con .NET 8 en Windows.


## Consultar bases de datos desde el chat

La primera integración permite consultas conversacionales sobre fuentes SQLite configuradas. El asistente descubre el esquema, propone una consulta, aplica la política SQL de solo lectura, ejecuta un máximo de 100 filas y entrega los resultados al modelo para redactar la respuesta.

Configura las fuentes locales en `appsettings.Local.json` (este archivo no se versiona):

```json
{
  "DataSources": [
    {
      "Name": "Mi base SQLite",
      "Provider": "SQLite",
      "ConnectionString": "Data Source=C:\\Datos\\mi-base.db",
      "IsEnabled": true,
      "ReadOnly": true
    }
  ]
}
```

Usa una ruta absoluta al archivo. La aplicación fuerza el modo de apertura SQLite de solo lectura independientemente de la cadena de conexión. Las consultas generadas deben ser una única sentencia `SELECT`; se rechazan operaciones de escritura, DDL, PRAGMA, comentarios y sentencias múltiples. El resultado se limita a 100 filas y 2.000 caracteres por celda.

**Estado:** SQLite es el primer proveedor conectado al flujo conversacional. MySQL y SQL Server requieren sus conectores antes de poder consultarse desde el chat. No se ejecutan comandos de escritura.
