# SmartPantry

Repositorio del Trabajo Práctico Integrador de Desarrollo de Software 2026.

## Integrantes

- Garnier Anna **AnnaGarnier**
- Garnier Sol **SolGarni**
- Prado Valentina **bluerose04**

## Requisitos

- Visual Studio 2022 o 2026 con Desarrollo de ASP.NET y web.
- Node.js 24.15.0 o superior.
- .NET SDK 10.
- Yarn 1.22.x, SQL Server Developer o Express.
- SQL Server Management Studio (SSMS).
- ABP Studio.
- Git.

## Configuración local

Las cadenas de conexión locales están en el `appsettings.json` de cada proyecto
y no llevan credenciales (autenticación integrada de Windows):

- `src/SmartPantry.DbMigrator/appsettings.json`
- `src/SmartPantry.HttpApi.Host/appsettings.json`

Cadena utilizada (debe ser la misma en ambos):

```
Server=(LocalDb)\MSSQLLocalDB;Database=SmartPantry;Trusted_Connection=True;TrustServerCertificate=True
```

### Secretos

Los secretos reales no se versionan. Se cargan desde
`src/SmartPantry.HttpApi.Host/appsettings.secrets.json` (ignorado por git):

```json
{
  "StringEncryption": { "DefaultPassPhrase": "<valor>" },
  "AuthServer": { "CertificatePassPhrase": "<valor>" }
}
```

## Puesta en marcha

### Restaurar dependencias ejecutando:

abp install-libs
dotnet restore SmartPantry.slnx
dotnet build SmartPantry.slnx --configuration Debug --no-restore

### Crear la base de datos ejecutando:

dotnet run --project .\src\SmartPantry.DbMigrator

### Iniciar el backend ejecutando:

dotnet run --project .\src\SmartPantry.HttpApi.Host

### Iniciar Angular:

cd angular
yarn start


## URLs locales

Backend: https://localhost:44320

Swagger: https://localhost:44320/swagger

Frontend: http://localhost:4200

## Listado de ítems de despensa (TP 10, bloque 5)

La pantalla Angular consume `ItemDespensaService.getList` y usa `ListService` porque el endpoint devuelve `PagedResultDto<ItemDespensaDto>`. Cada fila muestra el nombre, el vencimiento, la cantidad/unidad cuando existen y el estado de consumo. Para datos opcionales ausentes se muestra el texto localizado «No disponible»; no se reemplazan por valores supuestos. La pantalla separa carga, error (con reintento), lista vacía y resultados.

Las fechas se presentan con `DatePipe` y la configuración regional activa de Angular. El vencimiento es una fecha calendario: al recibir el formato ISO se construye como fecha local sin desplazar el día por zona horaria. El worker TP08 también aplica el criterio de fecha local del servidor (`DateTime.Today`), por lo que el criterio es local, no UTC.

Los ítems marcados como consumidos se conservan en la despensa como historial y siguen visibles con un estado diferenciado. También pueden eliminarse explícitamente desde la interfaz, previa confirmación.

## Localización y errores de la interfaz (TP 10, bloque 7)

Los textos de la pantalla y del menú «Mi despensa» usan claves del recurso `SmartPantry` con traducciones en español e inglés. El componente presenta errores de carga, edición y acciones con mensajes localizados y ofrece reintentar la carga. En esas solicitudes se usa `skipHandleError` para que el componente muestre el estado o mensaje contextual sin duplicarlo con el aviso genérico de ABP. Los detalles técnicos y mensajes internos del servidor no se exponen en la interfaz.

## Pruebas

Desde la raíz del repositorio:

```
dotnet test SmartPantry.slnx
```

Incluye tests unitarios del dominio y de la aplicación (con un mock de
`IExternalProductCatalogClient`), de integración con EF Core y SQLite en memoria,
y de seguridad HTTP (sin token, usuario común, administrador y propiedad de los
datos). La suite no usa internet.

Frontend, desde la carpeta `angular`:

```
yarn test
```

Los tests de integración con SQLite no comprueban las migraciones de SQL Server:
eso se verifica corriendo `DbMigrator` contra una base vacía.

## Integración continua

El workflow `.github/workflows/ci.yml` compila y prueba backend y frontend en cada
push y pull request. El resultado se ve en la pestaña *Actions* del repositorio.
No usa secretos ni los imprime en los logs.

## Verificación

Se verificó correctamente:

- Compilación de la solución .NET.
- Ejecución de DbMigrator.
- Creación de la base de datos SmartPantry.
- Creación de las tablas base de ABP.
- Ejecución de HttpApi.Host.
- Ejecución de Angular.


## Detener los procesos

- Visual Studio: Shift + F5.
- Terminal: Ctrl + C.


## About this solution

This is a layered startup solution based on [Domain Driven Design (DDD)](https://abp.io/docs/latest/framework/architecture/domain-driven-design) practises. All the fundamental ABP modules are already installed. Check the [Application Startup Template](https://abp.io/docs/latest/solution-templates/layered-web-application) documentation for more info.

### Pre-requirements

* [.NET10.0+ SDK](https://dotnet.microsoft.com/download/dotnet)
* [Node v18 or 20](https://nodejs.org/en)

### Configurations

The solution comes with a default configuration that works out of the box. However, you may consider to change the following configuration before running your solution:

* Check the `ConnectionStrings` in `appsettings.json` files under the `SmartPantry.HttpApi.Host` and `SmartPantry.DbMigrator` projects and change it if you need.

### Before running the application

* Run `abp install-libs` command on your solution folder to install client-side package dependencies. This step is automatically done when you create a new solution, if you didn't especially disabled it. However, you should run it yourself if you have first cloned this solution from your source control, or added a new client-side package dependency to your solution.
* Run `SmartPantry.DbMigrator` to create the initial database. This step is also automatically done when you create a new solution, if you didn't especially disabled it. This should be done in the first run. It is also needed if a new database migration is added to the solution later.

#### Generating a Signing Certificate

In the production environment, you need to use a production signing certificate. ABP Framework sets up signing and encryption certificates in your application and expects an `openiddict.pfx` file in your application.

To generate a signing certificate, you can use the following command:

```bash
dotnet dev-certs https -v -ep openiddict.pfx -p <contraseña>
```


It is recommended to use **two** RSA certificates, distinct from the certificate(s) used for HTTPS: one for encryption, one for signing.

For more information, please refer to: [OpenIddict Certificate Configuration](https://documentation.openiddict.com/configuration/encryption-and-signing-credentials.html#registering-a-certificate-recommended-for-production-ready-scenarios)

> Also, see the [Configuring OpenIddict](https://abp.io/docs/latest/Deployment/Configuring-OpenIddict#production-environment) documentation for more information.

### Solution structure

This is a layered monolith application that consists of the following applications:

* `angular`: Angular application.
* `SmartPantry.DbMigrator`: A console application which applies the migrations and also seeds the initial data. It is useful on development as well as on production environment.
* `SmartPantry.HttpApi.Host`: ASP.NET Core API application that is used to expose the APIs to the clients.

#### Test Projects

The `test` folder contains the following test projects:

* `SmartPantry.Application.Tests`: Application layer tests.
* `SmartPantry.Domain.Tests`: Domain layer tests.
* `SmartPantry.EntityFrameworkCore.Tests`: Entity Framework Core integration tests.



## Deploying the application

Deploying an ABP application follows the same process as deploying any .NET or ASP.NET Core application. However, there are important considerations to keep in mind. For detailed guidance, refer to ABP's [deployment documentation](https://abp.io/docs/latest/Deployment/Index).

### Additional resources


#### Internal Resources

You can find detailed setup and configuration guide(s) for your solution below:

* [Angular](./angular/README.md)

#### External Resources
You can see the following resources to learn more about your solution and the ABP Framework:

* [Web Application Development Tutorial](https://abp.io/docs/latest/tutorials/book-store/part-1)
* [Application Startup Template](https://abp.io/docs/latest/startup-templates/application/index)
 

