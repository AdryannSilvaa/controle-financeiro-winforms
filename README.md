# 💰 Controle Financeiro (WinForms)

[![ci](https://github.com/AdryannSilvaa/controle-financeiro-winforms/actions/workflows/ci.yml/badge.svg)](https://github.com/AdryannSilvaa/controle-financeiro-winforms/actions/workflows/ci.yml)
![.NET 8](https://img.shields.io/badge/.NET-8-512BD4?logo=dotnet)
![WinForms](https://img.shields.io/badge/Windows_Forms-desktop-0078D6?logo=windows)
![SQLite](https://img.shields.io/badge/SQLite-Dapper-003B57?logo=sqlite)

Aplicativo **desktop** de finanças pessoais feito em **C# / .NET 8 com Windows Forms**, usando **SQL puro com Dapper** sobre **SQLite**.

## ✨ Funcionalidades

- Lançamento de **receitas e despesas** por categoria, com edição e exclusão
- Navegação **mês a mês**, busca por descrição/categoria e filtro por tipo
- Cartões com **receitas, despesas e saldo** do mês
- **Gráfico de barras** dos últimos 6 meses, desenhado com GDI+ em um controle próprio (`GraficoBarras`), sem bibliotecas externas
- **Orçamento mensal por categoria**, com destaque quando o limite é ultrapassado
- **Importação e exportação de CSV** no padrão do Excel em português (`;` e vírgula decimal), com relatório das linhas com erro

## 🧱 Arquitetura e decisões

```
src/
├── Financas.Core/          # sem dependência de Windows Forms → testável em qualquer SO
│   ├── Modelos.cs          # Lancamento, Categoria, ResumoMensal, GastoCategoria
│   ├── BancoDeDados.cs     # criação do schema SQLite e conexões
│   └── FinancasService.cs  # regras de negócio, consultas SQL (Dapper) e CSV
└── Financas.WinForms/      # telas montadas em código e gráfico GDI+
tests/
└── Financas.Tests/         # xUnit com SQLite em memória
```

- **Dinheiro em centavos (`INTEGER`)**: valores monetários são gravados como inteiros para evitar erros de ponto flutuante (em `double`, `0,1 + 0,2 ≠ 0,3`). O teste `Valores_em_centavos_nao_perdem_precisao` soma dez lançamentos de R$ 0,10 e confere que o total é exatamente R$ 1,00.
- **SQL explícito com Dapper**: as consultas de relatório (`GROUP BY`, `LEFT JOIN`, `HAVING`) ficam visíveis no código, como em sistemas legados com SQL Server.
- **Datas em texto ISO (`yyyy-MM-dd`)**: o SQLite compara e ordena corretamente, e `substr(data, 1, 7)` agrupa por mês.
- **Regras fora da tela**: a interface só chama o `FinancasService`, e as regras são cobertas por testes automatizados.

## ▶️ Como executar

Requisitos: Windows e [.NET 8 SDK](https://dotnet.microsoft.com/download).

```bash
dotnet run --project src/Financas.WinForms
```

O banco é criado em `%LOCALAPPDATA%\ControleFinanceiro\financas.db`, já com categorias padrão. Para testar rápido, use **📥 Importar CSV** com o arquivo [`exemplo-importacao.csv`](exemplo-importacao.csv).

O executável pronto também fica disponível como artefato do último build na aba **Actions**.

## 🧪 Testes

```bash
dotnet test tests/Financas.Tests
```

## Licença

MIT
