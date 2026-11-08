# Feature: NET-API-SKELETON-TEMPLATE

## Objetivo
Crear el SKELETON + TEMPLATE que sirva como punto de partida para crear una skill de proyectos API backend .NET al estilo del usuario. NO se está escribiendo código nuevo de proyecto todavía — solo se documenta el patrón extraído de Volterp.

## Problema
Cada vez que el usuario pide un nuevo proyecto API .NET, hay que repetir las mismas explicaciones: Clean Architecture 4 capas, IRepositoryBase<T>, IServiceManager, DTOs en carpetas por entidad, Either pipeline, JWT auth, BCrypt, EF Core con Npgsql, exception middleware, rate limiting, swagger, tests con Moq/FluentAssertions. Eso es fricción.

## Por qué
Convertir el patrón de Volterp en un MD reutilizable:
- **SKELETON** = la forma (carpetas, proyectos, csproj, slnx, appsettings)
- **TEMPLATE** = qué código va en cada archivo del skeleton (con snippets reales)

Después ese MD alimenta la creación de una skill registrada en `~/.config/opencode/skills/`.

## Scope
**Incluye:**
- 5 proyectos: Domain, Application, Infrastructure, Api, Tests
- Convenciones de naming, folders, namespaces
- Snippets template de los archivos clave (AuditEntity, RepositoryBase, ServiceManager, Either pipelines, ExceptionMiddleware, etc.)
- Workflow para crear un nuevo proyecto desde el template
- Workflow para agregar una nueva entidad

**NO incluye:**
- Generador automático de proyectos (eso es fase posterior)
- Scripts `dotnet new` personalizados
- Configuración de CI/CD
- Deployment

## Constraints
- Lenguaje de artifacts: **inglés** (convención técnica del usuario)
- Lenguaje de conversación con el usuario: **español rioplatense**
- Stack fijo: .NET 10, EF Core 10, Npgsql, JWT, BCrypt, MapFlow, EitherWay, xUnit, Moq, FluentAssertions, Swashbuckle
- El MD debe ser un deliverable en sí mismo, no un prompt

## Authorized scope
Escribir 2 archivos:
1. `odd/tasks/dotnet-api-skeleton-template.md` (este)
2. `NET-API-SKELETON-TEMPLATE.md` (deliverable principal, en raíz)

## Acceptance criteria
- [x] MD tiene secciones claramente separadas: SKELETON y TEMPLATE
- [x] SKELETON incluye: estructura de carpetas, csproj, slnx, appsettings.json base
- [x] TEMPLATE incluye: snippet representativo de cada archivo patrón
- [x] Cada patrón tiene: ubicación, snippet, cuándo aplicarlo
- [x] Hay un workflow "cómo crear un proyecto nuevo desde este template"
- [x] Hay un workflow "cómo agregar una nueva entidad"
- [x] Convenciones de naming explícitas
- [x] Notas sobre decisiones intencionales del usuario (MapFlow, EitherWay, InMemoryExceptionLogStore)
- [x] Persistido en engram como decisión arquitectónica

## Task list
- [x] T1: Mapear estructura del proyecto (5 capas, ~120 archivos)
- [x] T2: Delegar análisis profundo de patrones al sub-agent de exploración
- [x] T3: Leer archivos clave para entender detalles finos (Program.cs, ServiceExtensions, RepositoryBase, CategoryService, UserService, etc.)
- [x] T4: Crear este feature doc ODD
- [x] T5: Escribir el MD principal `NET-API-SKELETON-TEMPLATE.md` con la estructura SKELETON + TEMPLATE
- [x] T6: Persistir la decisión en engram
- [x] T7: Presentar al usuario y esperar feedback — el feedback del 2026-11-08 ya está aplicado (ver "Correcciones del 2026-11-08")

## Verification
- Revisión manual del MD: ¿se entiende como punto de partida sin más contexto?
- ¿Cualquier desarrollador .NET puede tomar este MD y armar un proyecto siguiendo los snippets?
- ¿Las convenciones están explícitas y sin ambigüedad?

## Correcciones del 2026-11-08

El owner revisó el MD y lo contrastó con las reglas duras. Se aplicaron ediciones quirúrgicas (nunca reescrituras):

- **§2.2** — se documentaron las dos formas de `FlatMap` con su criterio de elección, las tres reglas duras del pipeline con su porqué, y las reglas de DTO: **un DTO por archivo** (con la salvedad de que un DTO chico puede agrupar sus propiedades) y **una carpeta por conjunto de DTOs**.
- **§2.2, §2.3, §2.4, §2.5, §4.2** — corregida la deriva `int` → `Guid` en ids, `companyId` y `userId`; el repo usa `Guid` en todo.
- **§2.2** — agregado `UnauthorizedException` (401): sin ella, un claim de tenant ausente se convertiría en un `Guid.Empty` que atravesaría el filtro de tenant.
- **§4.4** — reconciliado con el comportamiento real: el service intercepta antes que el middleware, así que una falla de base sale como 400. Registrada la decisión del owner de dejarlo así y de tratarlo como **detalle de implementación a revisitar**.
- **§4.8** — alineado con §2.2: las tres reglas duras y las dos formas de `FlatMap`.
- **§3.2** — el workflow de 7 pasos ahora incluye `ITenantScoped` (obligatorio: el guard falla el model build de EF sin él), `Constants.cs` y la regla de una clase por archivo.
- **§4.9** — agregadas las decisiones intencionales que faltaban: `ITenantScoped`, la regla de redondeo `decimal.Round(x, 2)` y el warning `CS9107`.

## Next steps
Después de que el usuario apruebe el MD:
1. Convertir el MD en una skill OpenCode registrada en `~/.config/opencode/skills/net-api-backend/`
2. Crear un script `new-dotnet-api.sh` que genere la estructura a partir del template
3. Empezar a usar la skill en el próximo proyecto API .NET que pida el usuario

## Relevant Files
- `D:\source\my_projects\Volterp\NET-API-SKELETON-TEMPLATE.md` — deliverable principal, actualizado el 2026-11-08
- `D:\source\my_projects\Volterp\odd\tasks\dotnet-api-skeleton-template.md` — este feature doc
- Volterp backend (código fuente del que se extraen los patrones)
