import { flushPromises, mount } from '@vue/test-utils'
import { describe, expect, it, vi } from 'vitest'
import type { AssistantResult } from '@/domain/ai/Assistant'
import AssistantResultView from '@/presentation/components/AssistantResultView.vue'
import MermaidDiagram from '@/presentation/components/MermaidDiagram.vue'

const OK = 'flowchart LR\n  A --> B'

describe('MermaidDiagram', () => {
  it('desenha o diagrama com o Mermaid e mostra o SVG', async () => {
    const w = mount(MermaidDiagram, { props: { code: OK } })
    expect(w.find('[data-test=mermaid-loading]').exists()).toBe(true)
    await vi.waitFor(() => expect(w.find('[data-test=mermaid-loading]').exists()).toBe(false)) // a primeira carga baixa o módulo
    await flushPromises()
    expect(w.find('[data-test=mermaid-svg] svg').exists()).toBe(true)
    expect(w.find('[data-test=mermaid-svg]').text()).toContain('flowchart LR')
    expect(w.find('[data-test=mermaid-source]').exists()).toBe(false)
    expect(w.find('[data-test=mermaid-error]').exists()).toBe(false)
  })

  it('"Ver código" mostra e esconde o texto do diagrama', async () => {
    const w = mount(MermaidDiagram, { props: { code: OK } })
    await flushPromises()
    await w.find('[data-test=mermaid-toggle]').trigger('click')
    expect(w.find('[data-test=mermaid-source]').text()).toContain('A --> B')
    expect(w.find('[data-test=mermaid-toggle]').text()).toBe('Ocultar código')
    await w.find('[data-test=mermaid-toggle]').trigger('click')
    expect(w.find('[data-test=mermaid-source]').exists()).toBe(false)
  })

  it('diagrama inválido não quebra a resposta: mostra o motivo e o código', async () => {
    const w = mount(MermaidDiagram, { props: { code: 'flowchart LR\n  INVALID' } })
    await flushPromises()
    expect(w.find('[data-test=mermaid-svg]').exists()).toBe(false)
    expect(w.find('[data-test=mermaid-error]').text()).toContain('Não foi possível desenhar o diagrama')
    expect(w.find('[data-test=mermaid-error]').text()).toContain('Parse error on line 2')
    expect(w.find('[data-test=mermaid-source]').text()).toContain('INVALID')
    expect(w.find('[data-test=mermaid-download]').exists()).toBe(false)
  })

  it('redesenha quando o código muda', async () => {
    const w = mount(MermaidDiagram, { props: { code: OK } })
    await flushPromises()
    await w.setProps({ code: 'sequenceDiagram\n  A->>B: oi' })
    await flushPromises()
    expect(w.find('[data-test=mermaid-svg]').text()).toContain('sequenceDiagram')
  })

  it('copia o código e baixa o SVG', async () => {
    const writeText = vi.fn().mockResolvedValue(undefined)
    vi.stubGlobal('navigator', { clipboard: { writeText } })
    const created: Blob[] = []
    URL.createObjectURL = vi.fn((b: Blob) => { created.push(b); return 'blob:x' })
    URL.revokeObjectURL = vi.fn()
    const click = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => {})
    const w = mount(MermaidDiagram, { props: { code: OK } })
    await flushPromises()
    await w.find('[data-test=mermaid-copy]').trigger('click')
    expect(writeText).toHaveBeenCalledWith(OK)
    await w.find('[data-test=mermaid-download]').trigger('click')
    expect(click).toHaveBeenCalled()
    expect(created[0].type).toContain('image/svg+xml')
    click.mockRestore()
  })
})

describe('AssistantResultView com diagramas', () => {
  const result = (content: string): AssistantResult => ({
    action: 'ArchitectureAnalysis', content, plan: null, provider: 'Anthropic', model: 'm', durationMs: 1000, contextTruncated: false, warning: null, review: null,
  })

  it('desenha o diagrama no meio da resposta e mantém o texto, as tabelas e os blocos de código', async () => {
    const content = `## Arquitetura\n\nTexto antes.\n\nflowchart LR\n  FE[Vue] --> API[.NET]\n  API --> DB[(PostgreSQL)]\n\n## Riscos\n\n| # | Risco |\n|---|---|\n| 1 | Acoplamento |\n\n\`\`\`csharp\nvar x = 1;\n\`\`\``
    const w = mount(AssistantResultView, { props: { result: result(content) } })
    await flushPromises()
    expect(w.findAllComponents(MermaidDiagram)).toHaveLength(1)
    expect(w.find('[data-test=mermaid-svg] svg').exists()).toBe(true)
    const body = w.find('[data-test=result-body]')
    expect(body.text()).toContain('Texto antes.')
    expect(body.find('h3').text()).toBe('Arquitetura')
    expect(body.find('table').exists()).toBe(true)
    expect(body.find('pre.md-code').text()).toContain('var x = 1;')
    // o diagrama não aparece também como parágrafo de texto
    expect(body.text()).not.toContain('FE[Vue] --> API[.NET]')
  })

  it('"Copiar" continua copiando a resposta inteira, com o código do diagrama', async () => {
    const writeText = vi.fn().mockResolvedValue(undefined)
    vi.stubGlobal('navigator', { clipboard: { writeText } })
    const content = '## T\n\n```mermaid\nflowchart LR\n A-->B\n```'
    const w = mount(AssistantResultView, { props: { result: result(content) } })
    await w.find('[data-test=result-copy]').trigger('click')
    expect(writeText).toHaveBeenCalledWith(content)
  })

  it('resposta sem diagramas não carrega o Mermaid', async () => {
    const w = mount(AssistantResultView, { props: { result: result('## Só texto\n\n- item') } })
    await flushPromises()
    expect(w.findAllComponents(MermaidDiagram)).toHaveLength(0)
  })
})
