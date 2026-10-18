import { describe, expect, it } from 'vitest'
import { ACTION_GROUPS, ASSISTANT_ACTIONS, actionInfo, planTotals, reviewProgress, shiftDays, validateAssistantRun, type AssistantRunInput, type ScheduleReview } from '@/domain/ai/Assistant'
import { renderMarkdown } from '@/domain/ai/Markdown'

const run = (over: Partial<AssistantRunInput> = {}): AssistantRunInput => ({
  accountId: 'a1', model: 'modelo', action: 'AnalyzeDelays', projectId: 'p1', input: null, ...over,
})

describe('validateAssistantRun', () => {
  it('exige conta e modelo', () => {
    expect(() => validateAssistantRun(run({ accountId: '' }))).toThrow('conta')
    expect(() => validateAssistantRun(run({ model: '  ' }))).toThrow('modelo')
  })

  it('exige o projeto nas análises e dispensa na criação de cronograma', () => {
    expect(() => validateAssistantRun(run({ projectId: null }))).toThrow('projeto')
    const ok = validateAssistantRun(run({ action: 'CreateSchedule', projectId: 'p1', input: 'Sistema de pedidos com catálogo, carrinho e pagamento.' }))
    expect(ok.projectId).toBeNull() // o destino só é escolhido ao aplicar a proposta
  })

  it('exige escopo detalhado e pergunta preenchida', () => {
    expect(() => validateAssistantRun(run({ action: 'CreateSchedule', input: '' }))).toThrow('Preencha')
    expect(() => validateAssistantRun(run({ action: 'CreateSchedule', input: 'curto' }))).toThrow('escopo')
    expect(() => validateAssistantRun(run({ action: 'Ask', projectId: null, input: '  ' }))).toThrow('Preencha')
    expect(validateAssistantRun(run({ action: 'Ask', projectId: null, input: ' Quem está sobrecarregado? ' })).input).toBe('Quem está sobrecarregado?')
  })

  it('o foco é opcional nas análises', () => {
    expect(validateAssistantRun(run()).input).toBeNull()
  })
})

describe('planTotals', () => {
  it('conta fases, tarefas, esforço e dependências', () => {
    const t = (level: number, durationDays: number, dependsOn: number[] | null = null) => ({ name: 'x', durationDays, level, resources: null, dependsOn, notes: null })
    expect(planTotals({ tasks: [t(0, 0), t(1, 3), t(1, 4, [2]), t(0, 0), t(1, 10, [2, 3])], summary: null, assumptions: null }))
      .toEqual({ phases: 2, tasks: 3, effortDays: 17, dependencies: 3 })
  })
})

describe('renderMarkdown', () => {
  it('escapa HTML antes de formatar (sem XSS)', () => {
    const html = renderMarkdown('## <img src=x onerror=alert(1)>\n\n**<script>alert(1)</script>**')
    expect(html).not.toContain('<img')
    expect(html).not.toContain('<script')
    expect(html).toContain('&lt;img')
    expect(html).toContain('<strong>&lt;script&gt;')
  })

  it('converte títulos, listas e ênfases', () => {
    const html = renderMarkdown('## Resumo\n\nTexto com **negrito**, *itálico* e `código`.\n\n- um\n- dois\n\n1. primeiro\n2. segundo')
    expect(html).toContain('<h3>Resumo</h3>')
    expect(html).toContain('<strong>negrito</strong>')
    expect(html).toContain('<em>itálico</em>')
    expect(html).toContain('<code>código</code>')
    expect(html).toContain('<ul><li>um</li><li>dois</li></ul>')
    expect(html).toContain('<ol><li>primeiro</li><li>segundo</li></ol>')
  })

  it('converte tabelas', () => {
    const html = renderMarkdown('| # | Ação |\n|---|------|\n| 1 | Revisar **escopo** |\n| 2 | Falar com o cliente |')
    expect(html).toContain('<table>')
    expect(html).toContain('<th>Ação</th>')
    expect(html).toContain('<td>Revisar <strong>escopo</strong></td>')
    expect(html.match(/<tr>/g)).toHaveLength(3)
  })

  it('remove cercas de código e junta linhas do mesmo parágrafo', () => {
    const html = renderMarkdown('```markdown\nlinha 1\nlinha 2\n```')
    expect(html).toBe('<p>linha 1<br>linha 2</p>')
  })

  it('não confunde asteriscos soltos com itálico', () => {
    expect(renderMarkdown('2 * 3 * 4')).toBe('<p>2 * 3 * 4</p>')
  })
})

describe('revisão do cronograma', () => {
  it('exige o projeto e aceita foco opcional', () => {
    expect(() => validateAssistantRun(run({ action: 'ReviewSchedule', projectId: null }))).toThrow('projeto')
    expect(validateAssistantRun(run({ action: 'ReviewSchedule' })).input).toBeNull()
  })

  it('calcula o deslocamento em dias entre duas datas', () => {
    expect(shiftDays('2026-11-20', '2026-11-27')).toBe(7)
    expect(shiftDays('2026-11-20', '2026-11-18')).toBe(-2)
    expect(shiftDays(null, '2026-11-18')).toBeNull()
  })

  it('resume o andamento das decisões (rejeitados e aplicados contam como decididos)', () => {
    const adj = (id: string) => ({ id }) as ScheduleReview['adjustments'][number]
    const review: ScheduleReview = { summary: '', risks: [], discarded: 0, adjustments: [adj('a'), adj('b'), adj('c'), adj('d')] }
    expect(reviewProgress(review, { a: { status: 'applied' }, b: { status: 'rejected' }, c: { status: 'failed', error: 'x' } }))
      .toEqual({ total: 4, applied: 1, rejected: 1, pending: 2 })
  })
})

describe('funções financeiras do assistente', () => {
  const FIN = ['FinancialAnalysis', 'CostReduction', 'ProfitMaximization', 'FinancialScenarios'] as const

  it('estão no grupo Financeiro e exigem o projeto, com foco opcional', () => {
    for (const id of FIN) {
      const info = actionInfo(id)
      expect(info.group).toBe('financial')
      expect(info.project).toBe('required')
      expect(info.input).toBe('optional')
    }
    expect(ASSISTANT_ACTIONS.filter((a) => a.group === 'financial')).toHaveLength(4)
  })

  it('as demais funções ficam em Gestão do projeto', () => {
    expect(ASSISTANT_ACTIONS.filter((a) => a.group === 'management').map((a) => a.id)).toContain('CreateSchedule')
    expect(ACTION_GROUPS.map((g) => g.id)).toEqual(['management', 'financial', 'technical'])
  })

  it('a validação pede o projeto antes de gastar uma chamada ao modelo', () => {
    const base = { accountId: 'a', model: 'm', projectId: null, input: null }
    for (const id of FIN) expect(() => validateAssistantRun({ ...base, action: id })).toThrow('Escolha o projeto.')
    expect(validateAssistantRun({ ...base, action: 'CostReduction', projectId: 'p' })).toMatchObject({ projectId: 'p', input: null })
  })
})

describe('análises técnicas dos repositórios', () => {
  const TECH = ['CodeReview', 'ArchitectureAnalysis', 'SecurityReview', 'TechnicalDebt', 'RepositoryHealth', 'DependenciesAnalysis', 'TestsAndPipeline', 'TechnicalOnboarding'] as const

  it('formam o grupo técnico, exigem o projeto e leem os repositórios', () => {
    expect(ASSISTANT_ACTIONS.filter((a) => a.group === 'technical').map((a) => a.id)).toEqual([...TECH])
    for (const id of TECH) {
      const info = actionInfo(id)
      expect(info.project).toBe('required')
      expect(info.input).toBe('optional')
      expect(info.repositories).toBe(true)
      expect(info.icon.length).toBeGreaterThan(0)
    }
  })

  it('as demais funções não leem repositórios', () => {
    expect(ASSISTANT_ACTIONS.filter((a) => a.group !== 'technical').every((a) => !a.repositories)).toBe(true)
  })

  it('exigem o projeto e repassam o repositório escolhido (em branco = todos)', () => {
    expect(() => validateAssistantRun(run({ action: 'CodeReview', projectId: null }))).toThrow('projeto')
    expect(validateAssistantRun(run({ action: 'CodeReview', repositoryUrl: '  https://github.com/acme/api  ' })).repositoryUrl).toBe('https://github.com/acme/api')
    expect(validateAssistantRun(run({ action: 'SecurityReview', repositoryUrl: '   ' })).repositoryUrl).toBeNull()
    expect(validateAssistantRun(run({ action: 'SecurityReview' })).repositoryUrl).toBeNull()
  })

  it('funções que não leem repositórios descartam o repositório informado', () => {
    expect(validateAssistantRun(run({ action: 'AnalyzeDelays', repositoryUrl: 'https://github.com/acme/api' })).repositoryUrl).toBeNull()
  })
})

describe('renderMarkdown — blocos de código', () => {
  it('renderiza cercas como bloco de código, escapado e sem interpretar o conteúdo', () => {
    const html = renderMarkdown('## Correção\n\n```csharp\n# não é título\nvar x = "<b>oi</b>";\n```\n\nDepois do bloco.')
    expect(html).toContain('<h3>Correção</h3>')
    expect(html).toContain('<pre class="md-code" data-lang="csharp"><code># não é título\nvar x = &quot;&lt;b&gt;oi&lt;/b&gt;&quot;;</code></pre>')
    expect(html).not.toContain('<b>oi')
    expect(html).toContain('<p>Depois do bloco.</p>')
  })

  it('aceita vários blocos e cerca sem linguagem, e uma cerca sem fechamento vai até o fim', () => {
    const two = renderMarkdown('```\na\n```\ntexto\n```mermaid\ngraph TD\n```')
    expect(two.match(/<pre/g)).toHaveLength(2)
    expect(two).toContain('data-lang="mermaid"')
    expect(renderMarkdown('```js\nconst a = 1')).toContain('<code>const a = 1</code>')
  })

  it('só desembrulha quando a resposta inteira vem em ```markdown', () => {
    expect(renderMarkdown('```markdown\n## Título\n\n- item\n```')).toBe('<h3>Título</h3>\n<ul><li>item</li></ul>')
    expect(renderMarkdown('```json\n{"a":1}\n```')).toContain('<pre class="md-code" data-lang="json">')
  })
})
