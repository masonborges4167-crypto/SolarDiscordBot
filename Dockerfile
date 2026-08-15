FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY ["SolarDiscordBot.csproj", "./"]
RUN dotnet restore "SolarDiscordBot.csproj"
COPY . .
RUN dotnet publish "SolarDiscordBot.csproj" -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/runtime:8.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "SolarDiscordBot.dll"]
