import { flushPromises, mount } from '@vue/test-utils'
import { describe, expect, it, vi } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'
import type { AssistantResult } from '@/domain/ai/Assistant'
import AssistantResultView from '@/presentation/components/AssistantResultView.vue'

const json = (b: unknown, status = 200) => new Response(JSON.stringify(b), { status, headers: { 'Content-Type': 'application/json' } })

const account = { id: 'a1', name: 'Claude', provider: 'Anthropic', authMode: 'ApiKey', isLocal: false, model: 'claude-sonnet-5-5', baseUrl: null, hasApiKey: true, apiKeyHint: '…1234', active: true, isDefault: true, updatedAt: '' }
const project = (id: string, name: string, repos: { name: string; url: string; branch: string }[]) =>
  ({ id, name, type: 'Api', version: '1.0', status: 'InProgress', groupId: null, groupName: null, createdAt: '2026-01-01T00:00:00Z', plannedValue: 0, returnValue: 0, repositories: repos })

const PROJECTS = [
  project('p1', 'Portal', [{ name: 'portal', url: 'https://github.com/acme/portal', branch: '' }, { name: 'api', url: 'https://github.com/acme/api', branch: '' }]),
  project('p2', 'Legado', []),
  project('p3', 'Único', [{ name: 'solo', url: 'https://github.com/acme/solo', branch: '' }]),
]

const apiResult: AssistantResult = {
  action: 'SecurityReview', content: '## Resumo de risco\n\nAlto.\n\n```csharp\nvar ok = Hash(pwd);\n```', plan: null, provider: 'Anthropic', model: 'claude-sonnet-5-5', durationMs: 4200,
  contextTruncated: false, warning: '1 possível(is) segredo(s) foram ocultados antes do envio ao modelo.', review: null,
  repositories: [
    { name: 'portal', url: 'https://github.com/acme/portal', branch: 'main', status: 'Ok', message: null, filesInRepository: 120, treeTruncated: false, filesSent: ['README.md', 'src/Auth.cs'], secretsHidden: 1 },
    { name: 'api', url: 'https://github.com/acme/api', branch: null, status: 'NoConnection', message: 'Sem conexão ativa para github.com.', filesInRepository: 0, treeTruncated: false, filesSent: [], secretsHidden: 0 },
  ],
}

async function openAssistant() {
  const runBodies: unknown[] = []
  const fetchMock = vi.fn().mockImplementation(async (url: string, init?: RequestInit) => {
    if (url.includes('/ai/assistant/run')) { runBodies.push(JSON.parse(String(init?.body))); return json(apiResult) }
    if (url.includes('/settings/ai/accounts') && url.includes('/models')) return json({ models: ['claude-sonnet-5-5'], defaultModel: 'claude-sonnet-5-5', source: 'provider', message: null })
    if (url.includes('/settings/ai/accounts')) return json([account])
    if (url.includes('/api/projects')) return json({ items: PROJECTS, total: PROJECTS.length, page: 1, pageSize: 100 })
    if (url.includes('/alerts')) return json({ items: [], overdue: 0, dueSoon: 0, stale: 0, dueSoonDays: 3, staleDays: 7 })
    if (url.includes('/public')) return json({ appName: 'Project Management', loginType: 'Single', backgroundImageUrl: null, ssoProviders: [] })
    return json([])
  })
  vi.stubGlobal('fetch', fetchMock)
  const { default: IaView } = await import('@/presentation/views/IaView.vue')
  const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/', component: IaView }, { path: '/configuracoes', component: { template: '<i/>' } }, { path: '/:rest(.*)*', component: { template: '<i/>' } }] })
  await router.push('/')
  const w = mount(IaView, { global: { plugins: [router], stubs: { RouterLink: { template: '<a><slot /></a>' } } } })
  await flushPromises()
  return { w, runBodies }
}

describe('Assistente IA — análise técnica dos repositórios', () => {
  it('lista o grupo "Análise técnica" com as 8 funções', async () => {
    const { w } = await openAssistant()
    const group = w.find('[data-test=group-technical]')
    expect(group.exists()).toBe(true)
    expect(group.findAll('button.ia-action')).toHaveLength(8)
    expect(group.text()).toContain('Revisar código')
    expect(group.text()).toContain('Revisar segurança')
  })

  it('escolhe repositório do projeto, avisa que o código vai ao modelo e envia o repositório', async () => {
    const { w, runBodies } = await openAssistant()
    await w.find('[data-test=group-technical] button.ia-action').trigger('click') // Revisar código
    expect(w.find('[data-test=ia-repo-note]').text()).toContain('amostra do código')
    expect(w.find('[data-test=ia-repo-note]').text()).toContain('sai da sua infraestrutura')

    await w.find('[data-test=ia-project]').setValue('p1')
    const options = w.find('[data-test=ia-repository]').findAll('option').map((o) => o.text())
    expect(options[0]).toContain('Todos os repositórios do projeto (2)')
    expect(options).toContain('api')

    await w.find('[data-test=ia-repository]').setValue('https://github.com/acme/api')
    await w.find('[data-test=ia-run]').trigger('click')
    await flushPromises()
    expect(runBodies[0]).toMatchObject({ action: 'CodeReview', projectId: 'p1', repositoryUrl: 'https://github.com/acme/api' })
  })

  it('sem escolher repositório analisa todos (em branco → nulo)', async () => {
    const { w, runBodies } = await openAssistant()
    await w.find('[data-test=group-technical] button.ia-action').trigger('click')
    await w.find('[data-test=ia-project]').setValue('p1')
    await w.find('[data-test=ia-run]').trigger('click')
    await flushPromises()
    expect(runBodies[0]).toMatchObject({ projectId: 'p1', repositoryUrl: null })
  })

  it('com um único repositório não mostra o seletor', async () => {
    const { w } = await openAssistant()
    await w.find('[data-test=group-technical] button.ia-action').trigger('click')
    await w.find('[data-test=ia-project]').setValue('p3')
    expect(w.find('[data-test=ia-repository]').exists()).toBe(false)
    expect(w.find('[data-test=ia-repo-note]').exists()).toBe(true)
  })

  it('projeto sem repositórios: explica e bloqueia a execução', async () => {
    const { w, runBodies } = await openAssistant()
    await w.find('[data-test=group-technical] button.ia-action').trigger('click')
    await w.find('[data-test=ia-project]').setValue('p2')
    expect(w.find('[data-test=ia-no-repos]').text()).toContain('não tem repositórios cadastrados')
    expect(w.find('[data-test=ia-repo-note]').exists()).toBe(false)
    expect(w.find('[data-test=ia-missing]').text()).toContain('repositórios')
    expect((w.find('[data-test=ia-run]').element as HTMLButtonElement).disabled).toBe(true)
    expect(runBodies).toHaveLength(0)
  })

  it('funções de gestão não mostram o seletor de repositório', async () => {
    const { w } = await openAssistant()
    await w.find('[data-test=group-management] button.ia-action:nth-child(3)').trigger('click') // Analisar atrasos
    await w.find('[data-test=ia-project]').setValue('p1')
    expect(w.find('[data-test=ia-repository]').exists()).toBe(false)
    expect(w.find('[data-test=ia-repo-note]').exists()).toBe(false)
  })
})

describe('AssistantResultView — fontes analisadas', () => {
  it('mostra o que foi enviado ao modelo, os repositórios não lidos e renderiza blocos de código', () => {
    const w = mount(AssistantResultView, { props: { result: apiResult } })
    expect(w.find('pre.md-code code').text()).toBe('var ok = Hash(pwd);')
    const sources = w.findAll('[data-test=result-source]')
    expect(sources).toHaveLength(2)
    expect(sources[0].text()).toContain('2 arquivos enviados de 120')
    expect(sources[0].text()).toContain('1 segredo(s) ocultado(s)')
    expect(sources[0].text()).toContain('src/Auth.cs')
    expect(sources[1].text()).toContain('não lido: Sem conexão ativa para github.com.')
    expect(w.find('[data-test=result-warning]').text()).toContain('ocultados')
  })

  it('resultados sem repositórios não mostram a seção', () => {
    const w = mount(AssistantResultView, { props: { result: { ...apiResult, repositories: null } } })
    expect(w.find('[data-test=result-sources]').exists()).toBe(false)
  })
})
