# lkd-build-dependencias-5-net — Build e dependências com NuGet e MSBuild no .NET 10

[![CI](https://github.com/LeaoSomogyi/lkd-build-dependencias-5-net/actions/workflows/ci.yml/badge.svg)](https://github.com/LeaoSomogyi/lkd-build-dependencias-5-net/actions/workflows/ci.yml)

![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)
![C# 14](https://img.shields.io/badge/C%23-14-239120?logo=csharp&logoColor=white)
![ASP.NET Core 10](https://img.shields.io/badge/ASP.NET%20Core-10%20MVC%20%2B%20Controllers-512BD4)
![NuGet](https://img.shields.io/badge/NuGet-lock%20file%20%2B%20auditoria-004880?logo=nuget&logoColor=white)
![CycloneDX 1.6](https://img.shields.io/badge/SBOM-CycloneDX%201.6-2E8B57)
![MongoDB 8](https://img.shields.io/badge/MongoDB-8-47A248?logo=mongodb&logoColor=white)
![k6](https://img.shields.io/badge/k6-load%20test-7D64FF?logo=k6&logoColor=white)
![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)

Este repositório faz parte da série **"ASP.NET Core vs Spring Boot"** que publico no LinkedIn. A ideia **não** é eleger
um vencedor, e sim mostrar os pontos fortes de cada stack implementando **exatamente o mesmo contrato HTTP e o mesmo
comportamento** dos dois lados. Este é o **post #5: build e dependências**.

O `pom.xml` e o `.csproj` respondem à mesma pergunta, "de que o meu app é feito?", com ênfases diferentes:

- **NuGet + .NET (este repo):** **restore reprodutível**, com um lock file que guarda versão e hash de cada pacote, e
  **auditoria de vulnerabilidades dentro do restore**. Os dois vêm prontos.
- **Maven + Spring Boot:** uma **lista curada** (um BOM com centenas de versões testadas juntas) e um **SBOM servido
  pelo próprio app**. Os dois vêm prontos.

O que falta em cada um cabe em poucas linhas, e cada repo escreve a sua metade.

- Este repo (.NET 10 / NuGet): <https://github.com/LeaoSomogyi/lkd-build-dependencias-5-net>
- Repo irmão (Java 25 / Spring Boot 4.2 / Maven): <https://github.com/LeaoSomogyi/lkd-build-dependencias-5-java>
- Repo central da série: <https://github.com/LeaoSomogyi/lkd-java-vs-net-posts>

---

## Sumário

1. [O que este repo demonstra](#1-o-que-este-repo-demonstra)
2. [Arquitetura](#2-arquitetura)
3. [Como rodar](#3-como-rodar)
4. [Tour pelo código](#4-tour-pelo-código)
5. [Anatomia do arquivo de build](#5-anatomia-do-arquivo-de-build)
6. [Lock file](#6-lock-file)
7. [Conflito de versões](#7-conflito-de-versões)
8. [Auditoria de vulnerabilidades](#8-auditoria-de-vulnerabilidades)
9. [Build reprodutível](#9-build-reprodutível)
10. [Pegadinhas](#10-pegadinhas)
11. [Lado a lado com o Maven e o Spring Boot](#11-lado-a-lado-com-o-maven-e-o-spring-boot)
12. [O que o .NET não tem pronto (e tudo bem)](#12-o-que-o-net-não-tem-pronto-e-tudo-bem)
13. [O que vem aí](#13-o-que-vem-aí)
14. [Testes](#14-testes)
15. [Performance](#15-performance)
16. [Estrutura de pastas](#16-estrutura-de-pastas)
17. [Licença](#17-licença)

---

## 1. O que este repo demonstra

Nove peças, cada uma visível num endpoint, num teste ou num passo do CI:

1. **Identidade do build** — `GET /api/build/info`: nome, versão e **commit** gravados na dll. No .NET não há nada a
   declarar: o SDK lê o `.git` sozinho.
2. **O que está realmente rodando** — `GET /api/build/dependencies`: os pacotes em execução, diretos e transitivos.
3. **"Por que este pacote está aqui?"** — `GET /api/build/dependencies/why?name=X`: o caminho mais curto do app até o
   pacote, o `dotnet nuget why` em runtime.
4. **SBOM CycloneDX** — `GET /api/build/sbom/application`. **Pronto no Spring Boot, à mão aqui.**
5. **Lock file** — `GET /api/build/lock` compara o `packages.lock.json` embutido com o que está rodando, e o CI quebra
   quando o lock não bate. **Pronto aqui, à mão no Maven.**
6. **Conflito de versões** — [`demos/conflito`](demos/conflito): o projeto pede uma versão mais antiga do que uma
   dependência exige. O NuGet barra (`NU1605`).
7. **Auditoria de vulnerabilidades** — dentro do restore. **Pronta aqui, à mão no Maven.**
8. **Build reprodutível** — o CI compila duas vezes e compara o SHA-256 da dll.
9. **Tempo de build** — [`scripts/build-bench.sh`](scripts/build-bench.sh), o mesmo script nos dois repos.

Além disso (herdado dos posts anteriores): CRUD com **MVC + Repository** sobre o MongoDB (documento **idêntico** ao do
Spring Data), **ProblemDetails (RFC 9457)** com `correlationId`, API key nas operações de escrita e **Swagger/OpenAPI**
nativo.

## 2. Arquitetura

### Os projetos

```mermaid
flowchart LR
    Client([Cliente HTTP])

    subgraph Api["Lkd.BuildDependencias.Api"]
        BC[BuildController]
        PC[ProductsController]
        BI[BuildInfoService]
        DS[DependencyService]
        INV[RuntimeInventory]
        SB[CycloneDxDocument]
        PS[ProductService]
        PR[MongoProductRepository]
    end

    subgraph Core["Lkd.BuildDependencias.Core (zero dependências)"]
        DG[DependencyGraph]
        LV[LockVerifier]
    end

    T["Lkd.BuildDependencias.Tests"]
    DB[(MongoDB<br/>lkd.products)]

    Client --> BC & PC
    BC --> BI & DS & SB
    DS --> INV --> DG
    DS --> LV
    SB --> INV
    PC --> PS --> PR --> DB
    T -.-> Api
    T -.-> Core
```

O **Core** é uma biblioteca pura: não conhece NuGet, Maven nem `.deps.json`, só nomes, versões e arestas. É o mesmo
desenho do módulo `core` do repo Java. Todo o `BuildController` responde com dados lidos **uma vez** (singletons), porque
o que o build gravou no artefato não muda em runtime.

### Do arquivo de dependências ao artefato

```mermaid
flowchart TB
    CS[".csproj<br/>o que eu quero (diretas)"]
    PP["Directory.Packages.props<br/>em que versão (CPM)"]
    NC["nuget.config<br/>de onde pode vir"]
    R{{"dotnet restore<br/>+ auditoria (NU1901 a NU1904)"}}
    LK["packages.lock.json<br/>versão e hash de TUDO (commitado)"]
    AS["obj/project.assets.json<br/>o grafo resolvido"]
    B{{"dotnet build / publish"}}
    DLL["Lkd.BuildDependencias.Api.dll<br/>1.0.0+commit, lock embutido"]
    DEPS["Lkd.BuildDependencias.Api.deps.json<br/>o que carregar em runtime"]
    E1["/api/build/info · /lock"]
    E2["/api/build/dependencies · /why · /sbom"]

    CS --> R
    PP --> R
    NC --> R
    LK <-->|"--locked-mode: confere<br/>--force-evaluate: reescreve"| R
    R --> AS --> B
    LK -->|EmbeddedResource| B
    B --> DLL --> E1
    B --> DEPS --> E2
```

O `.deps.json` é o arquivo que ninguém abre e que responde metade deste post. O SDK o grava ao lado da dll, o host do
.NET o lê para saber o que carregar, e o pacote `Microsoft.Extensions.DependencyModel` o entrega como objeto.

### Onde mora o framework

Compare o `total` do `/api/build/dependencies` nos dois repos. A diferença **não** quer dizer "o .NET tem menos código":

| | .NET | Spring Boot |
|---|---|---|
| Onde está o servidor web, o JSON, o MVC | no **framework compartilhado** (`Microsoft.AspNetCore.App`), na imagem base | **dentro do jar** (Tomcat, Spring, Jackson) |
| Aparece na lista de dependências? | não | sim |
| Quem corrige um CVE do framework | quem troca a **imagem base** (ou o runtime da máquina) | quem **recompila o jar** com outra versão |

Nos dois casos alguém precisa agir. O que muda é quem, e se o app precisa de um build novo.

## 3. Como rodar

**Pré-requisito: só Docker** (com Docker Compose v2). Não precisa ter o .NET SDK instalado para subir a aplicação.

```bash
docker compose up --build

# com o commit gravado na dll (o .git não entra no contexto do Docker):
SOURCE_COMMIT=$(git rev-parse HEAD) docker compose up --build
```

- API: <http://localhost:8082>
- **Swagger UI: <http://localhost:8082/swagger>** (documento OpenAPI em <http://localhost:8082/openapi/v1.json>)
- MongoDB: `localhost:27017` (se a porta estiver ocupada, por exemplo pelo compose do repo Java, use
  `MONGO_PORT=27018 docker compose up --build`)
- API key padrão: `lkd-demo-key` (troque com `API_KEY=minha-chave docker compose up --build`)

> Sem Docker, com o .NET 10 SDK e um Mongo local: `dotnet run --project src/Lkd.BuildDependencias.Api`
> (sobe em <http://localhost:8082> pelo `launchSettings.json`).

### Testando pelo Swagger

1. Abra <http://localhost:8082/swagger> e clique em **Authorize**.
2. Informe `lkd-demo-key` (header `X-Api-Key`), confirme em **Authorize** e feche a janela.
3. Em **POST /api/products**, clique em **Try it out** → **Execute**: o corpo de exemplo já vem preenchido (`201`). Os
   endpoints da tag **Build** não pedem chave.

### Exemplos com `curl`

```bash
BASE=http://localhost:8082
KEY=lkd-demo-key
CT='Content-Type: application/json'

curl -s $BASE/health
# {"status":"UP","stack":"aspnetcore-10"}

# --- Peça 1: identidade do build ---------------------------------------------------------
curl -s $BASE/api/build/info
# {"name":"lkd-build-dependencias-5-net","version":"1.0.0","commit":"<sha ou unknown>","stack":"aspnetcore-10",
#  "buildTool":"msbuild + nuget","runtime":".NET 10.0.x"}

# --- Peça 2: o que está rodando ------------------------------------------------------------
curl -s $BASE/api/build/dependencies | jq '{total, direct}'
curl -s "$BASE/api/build/dependencies?limit=3"
# {"total":...,"direct":4,"items":[{"name":"...","version":"...","direct":false}, ...]}   (o limit corta só os items)

# --- Peça 3: por que este pacote está aqui? --------------------------------------------------
curl -s "$BASE/api/build/dependencies/why?name=MongoDB.Bson"
# {"name":"MongoDB.Bson","version":"3.14.1","path":["lkd-build-dependencias-5-net","MongoDB.Driver","MongoDB.Bson"]}
curl -s "$BASE/api/build/dependencies/why?name=nao-existe"
# 404 {"title":"Dependency not found","detail":"Dependency 'nao-existe' was not found.","correlationId":"...", ...}
curl -s "$BASE/api/build/dependencies/why"
# 400 {"title":"Missing parameter","detail":"Query parameter 'name' is required.", ...}

# --- Peça 4: SBOM --------------------------------------------------------------------------
curl -s $BASE/api/build/sbom/application | jq '.components[0]'
curl -s $BASE/api/build/sbom/application > sbom.json    # pronto para um scanner que leia CycloneDX

# --- Peça 5: lock --------------------------------------------------------------------------
curl -s $BASE/api/build/lock
# {"inSync":true,"locked":...,"resolved":...,"drift":[]}

# --- CRUD ----------------------------------------------------------------------------------
curl -s -i -X POST $BASE/api/products -H "$CT" -d '{"name":"Teclado","sku":"KB-001","price":199.90,"stock":10}'
# 401 "Missing X-Api-Key header."
curl -s -X POST $BASE/api/products -H "$CT" -H "X-Api-Key: $KEY" -d '{"name":"","sku":"","price":0,"stock":-1}'
# 400 "One or more validation errors occurred."
ID=$(curl -s -X POST $BASE/api/products -H "$CT" -H "X-Api-Key: $KEY" \
  -d '{"name":"Teclado","sku":"KB-001","price":199.90,"stock":10}' | jq -r .id)
curl -s $BASE/api/products
curl -s $BASE/api/products/$ID
curl -s -X PUT $BASE/api/products/$ID -H "$CT" -H "X-Api-Key: $KEY" \
  -d '{"name":"Teclado 2","sku":"KB-001","price":149.90,"stock":5}'
curl -s -i -X DELETE $BASE/api/products/$ID -H "X-Api-Key: $KEY"
# 204
```

O [`scripts/smoke.sh`](scripts/smoke.sh) confere tudo isso e é o mesmo arquivo, byte a byte, do repo Java:
`BASE_URL=http://localhost:8082 ./scripts/smoke.sh`.

## 4. Tour pelo código

| Peça | Arquivo | O que faz |
|---|---|---|
| 1 | [`Services/BuildInfoService.cs`](src/Lkd.BuildDependencias.Api/Services/BuildInfoService.cs) | Lê `AssemblyInformationalVersion` (`1.0.0+<sha>`) e separa no `+` |
| 2 | [`Services/RuntimeInventory.cs`](src/Lkd.BuildDependencias.Api/Services/RuntimeInventory.cs) | `.deps.json` → grafo; descarta o que veio do framework compartilhado |
| 2, 3, 5 | [`Services/DependencyService.cs`](src/Lkd.BuildDependencias.Api/Services/DependencyService.cs) | Lista, `why` e comparação com o lock |
| 3 | [`Core/DependencyGraph.cs`](src/Lkd.BuildDependencias.Core/DependencyGraph.cs) | Busca em largura, vizinhos em ordem ordinal |
| 4 | [`Sbom/CycloneDxDocument.cs`](src/Lkd.BuildDependencias.Api/Sbom/CycloneDxDocument.cs) | O SBOM à mão, serializado uma vez |
| 5 | [`Services/PackagesLockFile.cs`](src/Lkd.BuildDependencias.Api/Services/PackagesLockFile.cs) · [`Core/LockVerifier.cs`](src/Lkd.BuildDependencias.Core/LockVerifier.cs) | Lê o lock embutido; compara com o que roda |
| 1 a 5 | [`Controllers/BuildController.cs`](src/Lkd.BuildDependencias.Api/Controllers/BuildController.cs) | Os endpoints, com o 400 e o 404 do `why` |
| 5, 7, 8 | [`Directory.Build.props`](Directory.Build.props) | Lock, auditoria e build determinístico, comentados |
| 2 | [`Directory.Packages.props`](Directory.Packages.props) | Todas as versões, num lugar só |
| 6 | [`demos/conflito/`](demos/conflito) | O conflito e o `run.sh` que prova o comportamento |
| 1, 5 | [`Dockerfile`](Dockerfile) | `restore --locked-mode` e o commit por `ARG` |
| 5 a 8 | [`.github/workflows/ci.yml`](.github/workflows/ci.yml) | Um passo para cada peça |
| 9 | [`scripts/build-bench.sh`](scripts/build-bench.sh) · [`build-bench.env`](scripts/build-bench.env) | O mesmo script nos dois repos; só o `.env` muda |

## 5. Anatomia do arquivo de build

No Maven, um `pom.xml` concentra quase tudo. No .NET, a mesma informação fica espalhada em arquivos pequenos, cada um com
um papel. O `.csproj` da API, por blocos:

```xml
<!-- 1. O SDK. Traz os targets do build E a referência ao framework compartilhado do ASP.NET Core.
     Maven: spring-boot-starter-parent + spring-boot-starter-webmvc, numa linha. -->
<Project Sdk="Microsoft.NET.Sdk.Web">

  <!-- 2. Módulo da mesma solution. A ordem de compilação sai daqui. Maven: <dependency> do módulo core. -->
  <ProjectReference Include="..\Lkd.BuildDependencias.Core\Lkd.BuildDependencias.Core.csproj" />

  <!-- 3. Dependências DIRETAS, sem versão. Maven: <dependency> sem <version>. -->
  <PackageReference Include="MongoDB.Driver" />
  <PackageReference Include="Microsoft.AspNetCore.OpenApi" />
  <PackageReference Include="Swashbuckle.AspNetCore.SwaggerUI" />
  <PackageReference Include="Microsoft.Extensions.DependencyModel" />

  <!-- 4. Só deste post: o lock vai dentro da dll. -->
  <EmbeddedResource Include="packages.lock.json" LogicalName="packages.lock.json"
                    Condition="Exists('packages.lock.json')" />
</Project>
```

O que **não** está nele vem de outro arquivo:

| Arquivo | Papel | Maven |
|---|---|---|
| [`global.json`](global.json) | Qual SDK pode compilar (`10.0.100`, aceitando versões mais novas da linha 10.0) | `requireMavenVersion`/`requireJavaVersion` do enforcer |
| [`nuget.config`](nuget.config) | De onde os pacotes podem vir. `<clear/>` ignora as fontes da máquina | `settings.xml` (que fica fora do repo) |
| [`Directory.Build.props`](Directory.Build.props) | Configuração comum a todos os projetos | parent POM |
| [`Directory.Packages.props`](Directory.Packages.props) | As versões (Central Package Management) | `<dependencyManagement>` |
| `packages.lock.json` (um por projeto) | Versão **e hash** de cada pacote, inclusive os transitivos | não existe |
| [`Lkd.BuildDependencias.sln`](Lkd.BuildDependencias.sln) | Quais projetos abrir/compilar juntos. Não define dependência | `<modules>` |

Duas coisas que confundem quem vem do Maven:

- **Herança por pasta, não por declaração.** Ninguém escreve `<parent>`. O MSBuild sobe as pastas a partir do `.csproj` e
  importa o **primeiro** `Directory.Build.props` que achar. Por isso `demos/conflito` tem um vazio: para não herdar nada.
- **CPM não é um BOM.** O `Directory.Packages.props` centraliza versões que **você** escolheu. O BOM do Spring Boot é uma
  lista que **alguém já testou junta**. É o ponto forte deles ([seção 12](#12-o-que-o-net-não-tem-pronto-e-tudo-bem)).

`CentralPackageTransitivePinningEnabled=true` aproxima o CPM do `dependencyManagement`: a versão central passa a valer
também para pacotes transitivos. É o jeito de corrigir um CVE três níveis abaixo com uma linha.

## 6. Lock file

**Pronto no NuGet.** Uma propriedade liga:

```xml
<RestorePackagesWithLockFile>true</RestorePackagesWithLockFile>
<RestoreLockedMode Condition="'$(CI)' == 'true'">true</RestoreLockedMode>
```

Cada projeto ganha um `packages.lock.json` com este formato (versões e hashes abreviados):

```json
{
  "version": 2,
  "dependencies": {
    "net10.0": {
      "MongoDB.Driver": {
        "type": "Direct",
        "requested": "[3.14.1, )",
        "resolved": "3.14.1",
        "contentHash": "<sha-512 em base64>",
        "dependencies": { "MongoDB.Bson": "3.14.1", "...": "..." }
      },
      "MongoDB.Bson": { "type": "Transitive", "resolved": "3.14.1", "contentHash": "..." },
      "lkd.builddependencias.core": { "type": "Project" }
    }
  }
}
```

Repare em `"requested": "[3.14.1, )"`: no NuGet, `Version="3.14.1"` quer dizer **"3.14.1 ou maior"**. O lock é o que
transforma o "ou maior" em "exatamente esta".

**O que ele barra, e quando:**

| Situação | Resultado |
|---|---|
| Alguém mudou uma versão nos `.props` e não atualizou o lock | `NU1004`, o restore falha (no CI e no `docker build`) |
| O pacote baixado tem conteúdo diferente do travado | `NU1403`, o restore falha **antes** de compilar |
| O arquivo de lock **não existe** | **nada**: o modo travado cria um e segue (ver pegadinha 1) |

### Quebre de propósito

Troque a versão do `Swashbuckle.AspNetCore.SwaggerUI` no `Directory.Packages.props` e rode:

```bash
dotnet restore Lkd.BuildDependencias.sln --locked-mode
# error NU1004: ... The packages lock file is inconsistent with the project dependencies so restore can't be run in
# locked mode. Disable the RestoreLockedMode MSBuild property or pass an explicit --force-evaluate option to run
# restore to update the lock file.
```

### Aceitando uma mudança

```bash
dotnet restore Lkd.BuildDependencias.sln --force-evaluate -p:RestoreLockedMode=false
git add '**/packages.lock.json'     # a mudança, com todos os transitivos, aparece no diff do PR
```

Sem SDK na máquina: faça o push e copie os arquivos do passo **"Lock que o CI geraria"**, que só roda quando o restore
travado falha.

### O hash viaja

O `contentHash` do lock é o mesmo valor que o SDK grava no `.deps.json` (`sha512-...`), e é o que o nosso SBOM publica em
`nuget:contentHash`. O teste `Content_hash_of_the_sbom_is_the_one_in_the_lock` confere essa corrente inteira.

## 7. Conflito de versões

O projeto pede `MongoDB.Bson` **3.13.0** direto. O `MongoDB.Driver` **3.14.1** exige `>= 3.14.1`. Quem ganha?

| | Regra | Neste conflito |
|---|---|---|
| **Maven** | "a mais próxima da raiz vence" | fica a versão antiga, **em silêncio** (o enforcer, com `requireUpperBoundDeps`, quebra o build) |
| **NuGet** | "a menor versão que atende a todos", e a referência direta vence | fica a versão antiga **e o restore falha**: `NU1605`, downgrade de pacote, é erro por padrão |

A referência direta vence nos dois. A diferença está em quem avisa sem você pedir. Para ver:

```bash
./demos/conflito/run.sh
# ou, sem o SDK instalado:
docker run --rm -v "$PWD":/w -w /w mcr.microsoft.com/dotnet/sdk:10.0 ./demos/conflito/run.sh
```

O script roda os dois modos e **falha se o comportamento não for o descrito** (é um passo do CI). Com `-p:Estrito=false`
o `NU1605` é silenciado, e o NuGet passa a se comportar como o Maven sem enforcer: o restore termina com a 3.13.0.

Quando não há referência direta, o NuGet escolhe a **menor** versão que atende a todos, não a mais nova. Um pacote
recém-publicado não entra no seu build sozinho.

## 8. Auditoria de vulnerabilidades

**Pronta no NuGet.** Todo `dotnet restore` consulta a base de vulnerabilidades da fonte e avisa: `NU1901` (baixa),
`NU1902` (moderada), `NU1903` (alta), `NU1904` (crítica). No .NET 10 a auditoria cobre também os pacotes **transitivos**
por padrão (`NuGetAuditMode=all`). O [`Directory.Build.props`](Directory.Build.props) só deixa os padrões à vista.

```bash
dotnet list Lkd.BuildDependencias.sln package --vulnerable --include-transitive
# CI de 17/12/2026: "has no vulnerable packages given the current sources" nos 3 projetos
```

São **avisos**, não erros. Para barrar os graves:

```xml
<WarningsAsErrors>$(WarningsAsErrors);NU1903;NU1904</WarningsAsErrors>
```

Este repo não faz isso de propósito: é um projeto de estudo que fica parado, e um CVE publicado amanhã quebraria o build de
um commit que ninguém mexeu. Num produto com alguém de plantão, faz sentido.

No Maven, a auditoria é do ecossistema, não da ferramenta: o repo irmão manda os pacotes do SBOM para a API do OSV.dev
num script.

## 9. Build reprodutível

O CI compila a API duas vezes, limpando entre uma e outra, e compara o SHA-256 da dll. O passo imprime os dois e falha se
diferirem; no CI do post, saíram iguais.

`Deterministic=true` já é o padrão do compilador: a mesma entrada gera a mesma dll, byte a byte, sem data nem GUID
aleatório dentro. `ContinuousIntegrationBuild=true` (só no CI) normaliza os caminhos da máquina. No Maven isso também
funciona, mas precisa de uma propriedade: `project.build.outputTimestamp`, porque o jar guarda a data de cada arquivo.

Uma ressalva: "a mesma entrada" inclui a versão do SDK e o commit, que entra na dll. Dois commits diferentes geram
dlls diferentes mesmo sem mudança de código.

## 10. Pegadinhas

### 1. `--locked-mode` sem lock file não falha

Se o `packages.lock.json` não existir, o `dotnet restore --locked-mode` **cria um** e termina com sucesso: a validação
só roda quando o arquivo está no disco (conferido no
[código do NuGet](https://github.com/NuGet/NuGet.Client/blob/release/7.9.x/src/NuGet.Core/NuGet.Commands/RestoreCommand/RestoreCommand.cs),
método `EvaluatePackagesLockFileAsync`). Alguém apaga o lock num PR e o CI continua verde. Por isso o passo do restore
confere antes se os três arquivos existem.

### 2. `DependencyContext` mistura o framework com os seus pacotes

`DependencyContext.Load` mescla o `.deps.json` do app com os do framework compartilhado. O `Microsoft.NETCore.App`
aparece como uma library de `Type == "package"`, igual a um pacote seu, só que sem hash e sem ninguém apontando para ela.
Filtrar só pelo tipo inflaria a lista e acusaria um drift falso no lock. A regra daqui é **"alcançável a partir do app"**
([`RuntimeInventory.cs`](src/Lkd.BuildDependencias.Api/Services/RuntimeInventory.cs)).

### 3. `DependencyContext.Default` nos testes é o do `testhost`

O `Default` usa o assembly de **entrada** do processo. Debaixo do `dotnet test`, quem entrou foi o `testhost`. Use
`Load(typeof(Program).Assembly)`.

### 4. O lock é por projeto

São três arquivos, e o restore da API no Docker precisa de **dois** (o dela e o do Core). Esquecer um no `COPY` não
quebra nada, pelo motivo da pegadinha 1, e aí a imagem é construída sem trava nenhuma. Aqui o `COPY` cita os arquivos pelo
nome, então um lock ausente derruba o `docker build`.

### 5. Um lock esquecido no disco liga o recurso sozinho

Basta existir um `packages.lock.json` na pasta do projeto para o NuGet passar a usá-lo e reescrevê-lo, mesmo sem a
propriedade. Por isso `demos/conflito` não tem um.

### 6. Pacote que o framework já traz some do grafo

No .NET 10 o restore **poda** os pacotes que o framework compartilhado já entrega. O `MongoDB.Driver` declara
`System.Buffers` e `Microsoft.Extensions.Logging.Abstractions`, e nenhum dos dois aparece no `/api/build/dependencies`.
Se você referenciar um deles direto, o SDK avisa com `NU1510`.

### 7. `packageSourceMapping` exige que todo pacote case com um padrão

Com o mapeamento ligado, um pacote sem padrão correspondente não é procurado em lugar nenhum e o restore falha. Com uma
fonte só, `*` resolve.

### 8. `TreatWarningsAsErrors` + auditoria = build que quebra sozinho

Ligar os dois faz um CVE novo derrubar um commit antigo. Se quiser os dois, use `<WarningsNotAsErrors>NU1901;NU1902;NU1903;NU1904</WarningsNotAsErrors>`.

### 9. O commit não chega ao Docker

O SDK lê o `.git`, e o `.git` fica fora do contexto do Docker (e deve ficar). O commit entra por `ARG SOURCE_COMMIT` →
`-p:SourceRevisionId`. O `ARG` é declarado **depois** do restore: antes dele, cada commit invalidaria o cache de pacotes.

### 10. Lições dos posts #1 a #4 já aplicadas

`OpenApiSecuritySchemeReference` com `context.Document`, `[ProducesResponseType]` 201/204, acentos sem escape no JSON,
`ValidateOnBuild`. A diferença intencional continua: POST **sem chave** e com **corpo inválido** dá **400** aqui e **401**
no Spring.

## 11. Lado a lado com o Maven e o Spring Boot

| Conceito | .NET (este repo) | Maven / Spring Boot |
|---|---|---|
| Arquivo do projeto | `.csproj` | `pom.xml` |
| Configuração herdada | `Directory.Build.props` (por pasta) + o `Sdk` | `<parent>` + `<pluginManagement>` |
| Versões centralizadas | `Directory.Packages.props` (CPM): lista sua | `<dependencyManagement>` / **BOM**: lista curada e testada |
| Multi-módulo | `.sln` + `ProjectReference` | `<modules>` |
| Identidade do pacote | package id (`MongoDB.Driver`) | `groupId:artifactId` |
| Cache local | `~/.nuget/packages` | `~/.m2/repository` |
| Escopo de teste | projeto de teste separado | `<scope>test</scope>` |
| "Não passe adiante" / "só para compilar" | `PrivateAssets="all"` / `ExcludeAssets="runtime"` | `<optional>` / `<scope>provided</scope>` |
| Conflito de versões | a menor que atende a todos, a direta vence; downgrade é erro | a mais próxima da raiz vence |
| Pré-release | sufixo (`1.0.0-beta.1`), imutável depois de publicado | `SNAPSHOT`, mutável |
| Fontes de pacotes | `nuget.config` + source mapping (commitado) | `settings.xml` + mirrors |
| Ciclo do build | targets do MSBuild | fases do ciclo de vida |
| "Por que isto está aqui?" | `dotnet nuget why`, `dotnet list package --include-transitive` | `mvn dependency:tree` |
| O que está desatualizado | `dotnet list package --outdated` | `mvn versions:display-dependency-updates` |
| Regras do build | `NU1605` (padrão), `global.json` | maven-enforcer-plugin |
| Framework no artefato | fora (framework compartilhado) | dentro (fat jar, em camadas) |
| Lock file | `packages.lock.json` | não tem |

### O que um lado tem pronto e o outro codifica à mão

| Recurso | Tem pronto | No outro lado, à mão | Onde fica observável |
|---|---|---|---|
| **SBOM servido pelo app** | **Spring Boot**: declarar o plugin do CycloneDX e expor o endpoint `sbom` do Actuator | **.NET**: [`CycloneDxDocument.cs`](src/Lkd.BuildDependencias.Api/Sbom/CycloneDxDocument.cs) + controller | `GET /api/build/sbom/application` |
| **Lock file** | **NuGet**: `RestorePackagesWithLockFile` + `--locked-mode` | **Maven**: `dependencies.lock` escrito e conferido por um teste, a partir do SBOM | `GET /api/build/lock` e o build que quebra |
| **Auditoria de vulnerabilidades** | **NuGet**: dentro de todo restore, inclusive as transitivas | **Maven**: script que consulta o OSV.dev com os pacotes do SBOM | passo "Auditoria" do CI |

## 12. O que o .NET não tem pronto (e tudo bem)

### SBOM em runtime

No Spring Boot são duas declarações: o `cyclonedx-maven-plugin` (o parent já traz versão e configuração) e o endpoint
`sbom` do Actuator. Zero linhas de Java.

Aqui, [`CycloneDxDocument.cs`](src/Lkd.BuildDependencias.Api/Sbom/CycloneDxDocument.cs) monta o documento a partir do mesmo
grafo da peça 2. Funciona porque o `.deps.json` já tem quase tudo que um SBOM pede: nome, versão, hash e quem depende de
quem. O que ele **não** tem, e o do Maven tem, são as **licenças**.

Para gerar o arquivo no CI existem ferramentas prontas: o [`dotnet-CycloneDX`](https://github.com/CycloneDX/cyclonedx-dotnet)
e o [`Microsoft.Sbom.Targets`](https://github.com/microsoft/sbom-tool) (no `dotnet pack`). Num projeto de verdade, comece
por elas. O que nenhuma faz é servir o documento por HTTP, que é o que este post quis comparar.

### Um BOM curado

O Spring Boot publica uma lista de centenas de bibliotecas, **de terceiros inclusive**, com versões testadas juntas.
Atualizar o parent atualiza tudo. No .NET, o equivalente para as bibliotecas da Microsoft é o próprio framework
compartilhado (uma versão só, nada a declarar), mas para o resto do ecossistema (MongoDB, Swashbuckle, xUnit) a
combinação de versões é responsabilidade sua. O CPM organiza a lista, não a escolhe.

Em troca, o repo Java precisou escrever à mão o lock file e a auditoria: veja a seção "O que o Spring não tem pronto (e
tudo bem)" do [README do irmão](https://github.com/LeaoSomogyi/lkd-build-dependencias-5-java).

## 13. O que vem aí

**No .NET 10, já disponível:**

- **Package pruning** ligado por padrão ([pegadinha 6](#6-pacote-que-o-framework-já-traz-some-do-grafo)). A
  [Microsoft fala](https://devblogs.microsoft.com/dotnet/nuget-package-pruning-in-dotnet-10/) em 70% menos avisos de
  vulnerabilidade transitiva e restore até 50% mais rápido por projeto. São números deles, não medidos aqui.
- **Auditoria de transitivas** por padrão.
- **`dotnet package update --vulnerable`**: sobe só o que tem CVE.

**No Maven 4, ainda release candidate:** um POM de build (4.1.0) separado do POM publicado, `<subprojects>` no lugar de
`<modules>` e o packaging `bom`. Exige Java 17 para rodar. Lock file continua fora.

## 14. Testes

Pré-requisito: .NET 10 SDK.

```bash
dotnet test
```

Ficam em [`tests/Lkd.BuildDependencias.Tests`](tests/Lkd.BuildDependencias.Tests) e não precisam de Mongo: a API sobe
inteira com `WebApplicationFactory<Program>`, com um repository em memória. O inventário, o SBOM e o lock são os **reais**,
lidos da dll e do `.deps.json` da API. Cobrem:

- **Core:** caminho direto e transitivo, empate pela ordem ordinal, ciclo, nome inexistente; lock em dia, versão diferente,
  pacote ausente, e sobra no lock que não é diferença.
- **Peça 1:** os campos do `info` e a separação no `+` (com commit, sem commit, com `unknown`).
- **Peças 2 e 3:** totais, ordem, `limit` nas bordas (0, 1, 9999, texto), as diretas são exatamente as do `.csproj`, os
  itens são exatamente os pacotes do `.deps.json`; `why` com 200, 404 e 400.
- **Peça 4:** content type, toda dependência em `components`, grafo fechado, 404.
- **Peça 5:** todo pacote do lock com versão e `contentHash`, lock em dia, drift com um lock adulterado.
- CRUD, API key, ProblemDetails com `correlationId`, escala do decimal, Swagger/OpenAPI e a factory subindo sem
  `IMongoClient`.

> O build da imagem Docker **não** roda os testes. O CI roda `dotnet test` e depois sobe o compose e executa o
> [`scripts/smoke.sh`](scripts/smoke.sh), que também confere se o commit do `/api/build/info` é o do push.

## 15. Performance

### Tempo de build

[`scripts/build-bench.sh`](scripts/build-bench.sh) é **idêntico** nos dois repos e roda tudo dentro do container do SDK, com
o cache de pacotes vazio no começo de cada rodada:

```bash
docker compose build app          # para o tamanho da imagem final entrar no resultado
./scripts/build-bench.sh          # 3 rodadas, grava perf/results/build-aspnetcore-10.json
```

| Fase | O que mede | .NET 10 |
|---|---|---|
| `cold` | cache vazio: baixa os pacotes e compila | _(preenchido após a validação local)_ |
| `clean` | cache cheio, artefatos apagados | _(preenchido após a validação local)_ |
| `noop` | roda de novo sem mudar nada | _(preenchido após a validação local)_ |
| `incremental` | muda um arquivo do Core | _(preenchido após a validação local)_ |
| Cache de pacotes | | _(preenchido após a validação local)_ |
| Artefato (`out/`) | | _(preenchido após a validação local)_ |
| Bibliotecas de terceiros no artefato | | _(preenchido após a validação local)_ |
| Imagem final | | _(preenchido após a validação local)_ |

**Leia com cuidado:** a imagem do SDK do .NET já traz o ASP.NET Core dentro, e a do Maven não traz nem os plugins do
próprio Maven. O `cold` mede isso também, e não só a velocidade de cada ferramenta. O mesmo vale para o tamanho do
artefato: o framework está dentro do jar e fora do `out/`. A comparação mais justa de tamanho é a da imagem final.

### Carga (k6)

O [`perf/load.js`](perf/load.js) também é idêntico nos dois repos:

```bash
docker compose up --build -d --wait mongo app
docker compose --profile perf run --rm k6      # grava perf/results/summary-aspnetcore-10.json
docker compose down -v
```

1. **`app`** (50 VUs, 30 s): produto por id, dependências (10 itens), `why` e `lock`. Respostas de tamanho parecido nos
   dois lados: é este cenário que entra na comparação.
2. **`sbom`** (20 req/s, 10 s): o documento CycloneDX inteiro. O tamanho é muito diferente entre as stacks, então ele é
   medido à parte.

Rode **duas vezes**: a primeira inclui o aquecimento (JIT, pool de conexões). `cpus: "2"` e `mem_limit: 1g` são iguais nos
dois composes.

### Resultados

| Stack | req/s (mín–máx) | p50 | p95 | p99 (mín–máx) |
|---|---|---|---|---|
| ASP.NET Core 10 | 58.349 (56.567–68.168) | 0,60 ms | 1,62 ms | 2,97 ms (2,43–3,26) |

Medianas das rodadas 2 a 5 (a 1 é warmup), 5 rodadas por stack alternando a ordem, `down -v` entre rodadas, 17/12/2026, Apple M5, Docker 29.9.3, k6 v2.4.0, 2 CPUs e 1 GB por app, Java 25 (G1) e .NET 10.0.16. Cenário `app` (50 VUs, 30 s).

> **Como o req/s foi calculado:** requisições do cenário `app` ÷ 30 s. O `rate` que o k6 mostra no resumo (37.926) é menor porque
> ele divide pela duração do teste inteiro (46 s), que inclui o cenário `sbom`.

## 16. Estrutura de pastas

```text
lkd-build-dependencias-5-net/
├── Lkd.BuildDependencias.sln
├── global.json                    # qual SDK compila
├── nuget.config                   # de onde os pacotes vêm (clear + source mapping)
├── Directory.Build.props          # comum a todos: versão, lock, auditoria, reprodutibilidade
├── Directory.Packages.props       # as versões (CPM + pinning de transitivas)
├── Dockerfile                     # restore --locked-mode -> publish -> aspnet:10.0, usuário não-root
├── docker-compose.yml             # mongo + app + k6 (profile "perf")
├── demos/
│   └── conflito/                  # NU1605, fora da solution; run.sh prova o comportamento
├── perf/
│   ├── load.js                    # k6 (idêntico ao do repo Java)
│   └── results/                   # summary-<stack>.json e build-<stack>.json (gerados)
├── scripts/
│   ├── smoke.sh                   # contrato HTTP (idêntico ao do repo Java)
│   ├── build-bench.sh             # tempo de build (idêntico ao do repo Java)
│   └── build-bench.env            # o que muda entre as stacks
├── src/
│   ├── Lkd.BuildDependencias.Core/    # Dependency, DependencyGraph, LockVerifier (+ packages.lock.json)
│   └── Lkd.BuildDependencias.Api/     # o app web (+ packages.lock.json, embutido na dll)
│       ├── Configuration/         # AddBuildInventory, JSON, Mongo, OpenAPI
│       ├── Controllers/           # Build, Products, Health
│       ├── Domain/ Dtos/ Repositories/
│       ├── Sbom/                  # CycloneDxDocument
│       ├── Services/              # BuildInfoService, RuntimeInventory, DependencyService, PackagesLockFile, ProductService
│       └── Web/                   # ApiKeyFilter, CorrelationId, GlobalExceptionHandler, ProblemDetails
└── tests/
    └── Lkd.BuildDependencias.Tests/   # Core + API (+ packages.lock.json)
```

## 17. Licença

Distribuído sob a licença [MIT](LICENSE). © 2026 Leão Somogyi.
