# ChatSimproAI

Asistente de escritorio WPF para consultar modelos de lenguaje y, progresivamente, fuentes de datos y documentos.

## Requisitos

- Windows 10/11
- .NET 8 SDK
- Visual Studio 2022/2026 con la carga de trabajo de desarrollo de escritorio .NET

## Ejecutar

1. Clonar el repositorio.
2. Abrir `ChatSimproAI.csproj` o la solución en Visual Studio.
3. Revisar `appsettings.json`.
4. Restaurar paquetes y ejecutar el proyecto.

## Configuración

La aplicación carga `appsettings.json` desde el directorio de salida.

```json
{
  "AI": {
    "BaseUrl": "http://127.0.0.1:1234/v1",
    "Model": "nombre-del-modelo-cargado",
    "Temperature": 0.2
  },
  "DataSources": []
}
```

- `AI.BaseUrl`: URL base compatible con la API OpenAI, incluido el segmento `/v1`.
- `AI.Model`: identificador exacto del modelo expuesto por el servidor.
- `AI.Temperature`: temperatura entre 0 y 2.
- `DataSources`: configuración reservada para conexiones de datos; el conector implementado actualmente es SQLite.

No guardar contraseñas ni cadenas de conexión sensibles en un repositorio público. Usar configuración local no versionada o un almacén seguro cuando se incorporen proveedores con credenciales.

## Organización

- `Application`: contratos y casos de uso.
- `Core`: modelos y conceptos centrales.
- `Infrastructure`: integración con IA, bases de datos, documentos y Skills.
- `Presentation`: ventanas, diálogos, modelos de presentación y ViewModels.
- `Configuration`: lectura y validación de configuración.

## Estado funcional

- Chat mediante API compatible con OpenAI/LM Studio.
- Lectura de documentos PDF, DOCX y TXT.
- Importación y activación de Skills.
- Descubrimiento de esquema SQLite.
- El envío completo de documentos al modelo es contexto directo limitado; todavía no constituye un pipeline RAG con indexación y recuperación vectorial.
- MySQL y SQL Server están contemplados en el diseño, pero sus conectores todavía no están implementados.
