# GameOptimizer

[![CI](https://github.com/joaogabgr/GameOptimizer/actions/workflows/ci.yml/badge.svg)](https://github.com/joaogabgr/GameOptimizer/actions/workflows/ci.yml)
[![License: Apache 2.0](https://img.shields.io/badge/License-Apache_2.0-blue.svg)](LICENSE)

Diagnóstico e otimização de Windows 10/11 para jogos — Clean Architecture + DDD,
motor de regras condicional a hardware e anti-cheat, aplicação reversível com
System Restore, atualização de drivers via Windows Update.

## Princípios

- **Diagnóstico antes de ação**: qualquer modificação exige snapshot do estado anterior e ponto de restauração.
- **Condicional a contexto**: cada regra valida hardware, versão do Windows e anti-cheat detectado antes de aplicar.
- **Reversível**: todas as alterações são registradas e podem ser desfeitas.
- **Sem placebos**: regras classificadas como `PLACEBO` não são oferecidas ao usuário.

## Estrutura

```
src/
  GameOptimizer.Domain/                Entidades, VOs, regras de domínio (sem dependências externas)
  GameOptimizer.Application/           Casos de uso, CQRS-lite, orquestração
  GameOptimizer.Infrastructure/        WMI, Registro, Serviços Windows, EF Core, Serilog, WUA COM
  GameOptimizer.Presentation.Console/  CLI
  GameOptimizer.Presentation.Wpf/      UI WPF/MVVM (CommunityToolkit.Mvvm)
tests/
  *.Tests/                             xUnit + Moq + FluentAssertions (>80% coverage)
docs/
  ARCHITECTURE.md, SPRINTS.md, RULES-CATALOG.md
```

## Requisitos

- Windows 10 2004+ (build 19041) ou Windows 11, x64
- **Para rodar o binário publicado**: nenhum pré-requisito — .NET 8 embutido (self-contained single-file)
- **Para compilar**: .NET 8 SDK
- **Executar como Administrador** para aplicadores e instalação de drivers (diagnóstico é read-only e não requer admin)

## Download

Versões estáveis em [GitHub Releases](https://github.com/joaogabgr/GameOptimizer/releases).
Basta baixar `GameOptimizer.Ui.exe` e executar.

## Build & Test

```powershell
dotnet restore
dotnet build -c Release
dotnet test
```

Publicar como executável único portátil:

```powershell
dotnet publish src/GameOptimizer.Presentation.Wpf `
  -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -o publish/wpf-win-x64
```

## Funcionalidades

| Aba | O que faz |
|---|---|
| Diagnóstico | Enumera ~16 regras (HAGS, VBS, GameDVR, Nagle, Power Plan, etc.) e oferece "Otimizar Tudo" para as seguras |
| Regras (avançado) | Controle fino: aplicar/reverter rule-a-rule |
| Bloatware | Lista ~22 pacotes AppX conhecidos com checkbox + remoção em lote |
| Drivers | Enumera drivers PnP, backup via `pnputil`, detecção e instalação de updates via Windows Update COM API |
| Histórico | Rollback de sessões completas |

## Code signing policy

Binários oficiais distribuídos via [GitHub Releases](https://github.com/joaogabgr/GameOptimizer/releases)
são assinados pela **[SignPath Foundation](https://signpath.org/)** — um serviço
gratuito de assinatura de código para projetos open-source verificados. O
certificado é emitido para "SignPath Foundation" e a assinatura é aplicada
automaticamente pelo SignPath em resposta a builds verificados do GitHub Actions
deste repositório.

A política de assinatura adotada:

- Apenas binários produzidos pelo workflow [`ci.yml`](.github/workflows/ci.yml) a
  partir do branch `main` (ou tags `v*`) são submetidos para assinatura.
- Builds locais ou de forks **não são assinados** — se você baixar um `.exe` de
  outra origem, verifique a assinatura antes de executar.
- A signing request requer aprovação de pelo menos um mantenedor listado neste
  repositório antes que o SignPath emita o binário assinado.
- Nenhum código proprietário ou dependência não-OSS é incluída em builds assinados.

Para verificar a assinatura de um binário baixado, use PowerShell:

```powershell
Get-AuthenticodeSignature .\GameOptimizer.Ui.exe | Format-List *
```

O campo `SignerCertificate.Subject` deve conter `SignPath Foundation` para
binários oficiais.

## Segurança

Relate vulnerabilidades via [GitHub Security Advisories](https://github.com/joaogabgr/GameOptimizer/security/advisories/new)
— veja [SECURITY.md](SECURITY.md).

## Licença

[Apache License 2.0](LICENSE) — veja também [NOTICE](NOTICE).

## Código de conduta

Este projeto adota o [Contributor Covenant v2.1](CODE_OF_CONDUCT.md).
