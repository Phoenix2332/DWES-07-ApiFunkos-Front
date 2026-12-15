# Etapa 1: compilar (tiene el kit completo)
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Primero los .csproj, para que la caché de Docker no vuelva a hacer el restore en cada
# cambio de código. El proyecto de la visión depende del compartido, así que entran los dos.
COPY ["FunkoApp.Shared/FunkoApp.Shared.csproj", "FunkoApp.Shared/"]
COPY ["FunkoApp.RazorPages/FunkoApp.RazorPages.csproj", "FunkoApp.RazorPages/"]
RUN dotnet restore "FunkoApp.RazorPages/FunkoApp.RazorPages.csproj"

COPY . .
RUN dotnet publish "FunkoApp.RazorPages/FunkoApp.RazorPages.csproj" -c Release -o /app/publish

# Etapa 2: ejecutar (solo lo necesario para correr: sin SDK, sin fuentes)
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS ejecucion
WORKDIR /app
COPY --from=build /app/publish .

# La imagen mínima no trae curl: se instala SOLO para el sondeo de salud. Tiene que ser
# aquí, todavía como root; después ya cambia el usuario (receta del ejemplo 11-ProductosWeb).
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

# Usuario de sistema, no root (punto 25.5): el /app queda a su nombre para que pueda
# escribir en wwwroot/uploads sin privilegios.
RUN useradd --create-home --uid 10001 appuser \
    && chown -R appuser:appuser /app
USER appuser

# El orquestador y servicios como Render preguntan por la salud del contenedor.
HEALTHCHECK --interval=10s --timeout=3s --start-period=15s --retries=3 \
    CMD curl -fsS http://localhost:8080/health || exit 1

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "FunkoApp.RazorPages.dll"]
