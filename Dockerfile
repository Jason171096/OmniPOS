# Etapa 1: Compilación
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Copia el archivo .csproj y restaura dependencias
COPY ["backend/OmniPOS.Api/OmniPOS.Api.csproj", "backend/OmniPOS.Api/"]
RUN dotnet restore "backend/OmniPOS.Api/OmniPOS.Api.csproj"

# Copia el resto del código fuente y publica en modo Release
COPY backend/ backend/
WORKDIR "/src/backend/OmniPOS.Api"
RUN dotnet publish "OmniPOS.Api.csproj" -c Release -o /app/publish /p:UseAppHost=false

# Etapa 2: Ejecución ligera en producción
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

# Railway inyecta la variable PORT; Kestrel escuchará en ese puerto
ENV ASPNETCORE_URLS=http://+:${PORT:-8080}
ENTRYPOINT ["dotnet", "OmniPOS.Api.dll"]