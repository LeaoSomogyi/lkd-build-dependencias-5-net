# syntax=docker/dockerfile:1

# =============================================================================
# Stage 1 — build (SDK completo; nada disso vai para a imagem final)
# =============================================================================
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source

# 1) Só o que define DEPENDÊNCIAS. Enquanto isto não mudar, a camada do restore vem do cache do Docker: alterar um .cs
#    não baixa pacote nenhum de novo.
#      global.json             qual SDK pode compilar
#      nuget.config            de onde os pacotes podem vir
#      Directory.*.props       configuração comum e versões (CPM)
#      .csproj                 dependências diretas
#      packages.lock.json      versões e hashes exatos, um por projeto. Sem ele, o --locked-mode não teria o que conferir.
COPY global.json nuget.config Directory.Build.props Directory.Packages.props ./
COPY src/Lkd.BuildDependencias.Core/Lkd.BuildDependencias.Core.csproj src/Lkd.BuildDependencias.Core/packages.lock.json src/Lkd.BuildDependencias.Core/
COPY src/Lkd.BuildDependencias.Api/Lkd.BuildDependencias.Api.csproj src/Lkd.BuildDependencias.Api/packages.lock.json src/Lkd.BuildDependencias.Api/
# --locked-mode: se o lock não bater com os .csproj/props, o build da imagem FALHA (NU1004) em vez de resolver outra versão.
RUN dotnet restore src/Lkd.BuildDependencias.Api/Lkd.BuildDependencias.Api.csproj --locked-mode

# 2) Código-fonte e publish (sem restore). Os testes NÃO rodam no build da imagem — veja "Testes" no README.
COPY src/ src/

# O .git não entra no contexto do Docker, então o SDK não tem como descobrir o commit sozinho: ele chega por argumento e
# vira o "+<sha>" do AssemblyInformationalVersion. Declarado só AQUI para um commit novo não invalidar a camada do restore.
ARG SOURCE_COMMIT=unknown
RUN dotnet publish src/Lkd.BuildDependencias.Api/Lkd.BuildDependencias.Api.csproj \
    -c Release \
    -o /app \
    --no-restore \
    -p:UseAppHost=false \
    -p:SourceRevisionId="$SOURCE_COMMIT"

# =============================================================================
# Stage 2 — runtime. O ASP.NET Core mora NESTA imagem base (Microsoft.AspNetCore.App), não na pasta publicada:
# corrigir um CVE do framework é trocar a imagem base. No jar do Spring Boot, é recompilar com outra versão.
# =============================================================================
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

ENV ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_RUNNING_IN_CONTAINER=true
EXPOSE 8080

COPY --from=build /app .

# As imagens oficiais do .NET 8+ já trazem o usuário não-root "app".
USER app

ENTRYPOINT ["dotnet", "Lkd.BuildDependencias.Api.dll"]
