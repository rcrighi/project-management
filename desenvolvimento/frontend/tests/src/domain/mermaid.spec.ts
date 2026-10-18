import { describe, expect, it } from 'vitest'
import { isMermaid, splitMarkdown } from '@/domain/ai/Markdown'

const DIAGRAM = `flowchart LR
  subgraph Frontend [Vue 3 SPA - Nginx :8082]
    V[views] --> S[services Axios]
    V --> P[Pinia auth store]
    R[router + guard]
  end
  S -->|/api JWT Bearer| C
  subgraph Backend [.NET 10]
    C[Api: Controllers, Middleware, Program.cs] --> A[Application: AppServices, DTOs, Validators]
    A --> D[Domain: Aggregate Aplicacao, Catálogos, interfaces de repositório]
    I[Infrastructure: EF Core, Repositórios, JWT, Excel/PDF] -.implementa.-> A
    I -.implementa.-> D
    C -.composition root.-> I
  end
  I --> DB[(PostgreSQL 16)]
  PY[tools/import_planilha.py] -->|HTTP| C`

const kinds = (src: string) => splitMarkdown(src).map((p) => p.kind)

describe('splitMarkdown — diagramas Mermaid', () => {
  it('reconhece a cerca ```mermaid e mantém o texto ao redor', () => {
    const parts = splitMarkdown(`## Arquitetura\n\nVisão geral:\n\n\`\`\`mermaid\n${DIAGRAM}\n\`\`\`\n\nDepois do diagrama.`)
    expect(parts.map((p) => p.kind)).toEqual(['html', 'mermaid', 'html'])
    expect(parts[0]).toMatchObject({ html: expect.stringContaining('<h3>Arquitetura</h3>') })
    expect(parts[1]).toEqual({ kind: 'mermaid', code: DIAGRAM })
    expect(parts[2]).toMatchObject({ html: expect.stringContaining('Depois do diagrama.') })
  })

  it('reconhece o diagrama solto, sem cerca (como veio da IA)', () => {
    const parts = splitMarkdown(`## Arquitetura\n\n${DIAGRAM}\n\n## Próximo título\n\ntexto`)
    expect(parts.map((p) => p.kind)).toEqual(['html', 'mermaid', 'html'])
    expect((parts[1] as { code: string }).code).toBe(DIAGRAM)
    expect((parts[2] as { html: string }).html).toContain('<h3>Próximo título</h3>')
  })

  it('reconhece o diagrama que é a resposta inteira', () => {
    expect(splitMarkdown(DIAGRAM)).toEqual([{ kind: 'mermaid', code: DIAGRAM }])
  })

  it('cerca sem linguagem (ou com outra) cujo conteúdo começa com um tipo de diagrama também é desenhada', () => {
    expect(kinds(`\`\`\`\nflowchart TD\n  A --> B\n\`\`\``)).toEqual(['mermaid'])
    expect(kinds(`\`\`\`text\nsequenceDiagram\n  A->>B: oi\n\`\`\``)).toEqual(['mermaid'])
  })

  it('reconhece os demais tipos de diagrama', () => {
    for (const first of ['graph TD', 'sequenceDiagram', 'classDiagram', 'stateDiagram-v2', 'erDiagram', 'gantt', 'journey', 'gitGraph', 'mindmap', 'pie title Bugs', 'timeline', 'C4Context'])
      expect(isMermaid('', `${first}\n  A --> B`)).toBe(true)
    expect(isMermaid('mermaid', 'qualquer coisa')).toBe(true)
    expect(isMermaid('mermaid', '   ')).toBe(false)
  })

  it('ignora comentários %% antes do tipo do diagrama', () => {
    expect(isMermaid('', '%% título\nflowchart LR\n A-->B')).toBe(true)
  })

  it('código comum continua sendo bloco de código no texto (não vira diagrama)', () => {
    const parts = splitMarkdown('Veja:\n\n```csharp\nvar x = 1;\n```\n\nFim.')
    expect(parts).toHaveLength(1)
    expect(parts[0]).toMatchObject({ kind: 'html', html: expect.stringContaining('<pre class="md-code" data-lang="csharp">') })
  })

  it('um parágrafo que apenas começa com "graph LR" não é confundido com diagrama', () => {
    expect(kinds('graph LR é a sintaxe usada para desenhar fluxos.\n\nOutro parágrafo.')).toEqual(['html'])
  })

  it('vários diagramas na mesma resposta', () => {
    const two = splitMarkdown(`\`\`\`mermaid\nflowchart LR\n A-->B\n\`\`\`\n\ntexto\n\n\`\`\`mermaid\nsequenceDiagram\n A->>B: oi\n\`\`\``)
    expect(two.filter((p) => p.kind === 'mermaid')).toHaveLength(2)
  })

  it('desembrulha a resposta inteira em ```markdown e ainda acha o diagrama dentro', () => {
    expect(kinds(`\`\`\`markdown\n## T\n\n\`\`\`mermaid\nflowchart LR\n A-->B\n\`\`\`\n\`\`\``)).toContain('mermaid')
  })

  it('texto sem diagramas continua um único trecho HTML escapado', () => {
    const parts = splitMarkdown('## Oi <script>alert(1)</script>')
    expect(parts).toHaveLength(1)
    expect((parts[0] as { html: string }).html).not.toContain('<script')
  })
})
