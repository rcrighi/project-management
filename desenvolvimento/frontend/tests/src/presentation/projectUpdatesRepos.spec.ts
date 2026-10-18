import { flushPromises, mount } from '@vue/test-utils'
import { describe, expect, it, vi } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'

const json = (b: unknown, status = 200) => new Response(JSON.stringify(b), { status, headers: { 'Content-Type': 'application/json' } })

async function open(repos: unknown[]) {
  const fetchMock = vi.fn().mockImplementation(async (url: string) => {
    if (url.includes('/repositories/activity')) return json(repos)
    if (url.includes('/repositories/vulnerabilities')) return json(repos.length ? [{ name: 'portal', url: 'https://github.com/acme/portal', provider: 'GitHub', status: 'Ok', message: null, connectionName: 'GH', counts: { critical: 0, high: 2, medium: 0, low: 0, total: 2 }, sources: [{ kind: 'Dependencies', status: 'Ok', message: null, counts: { critical: 0, high: 2, medium: 0, low: 0, total: 2 }, truncated: false }], topFindings: [] }] : [])
    if (url.includes('/dashboard/history')) return json([])
    if (url.includes('/history?take')) return json([])
    if (url.includes('/alerts')) return json({ items: [], overdue: 0, dueSoon: 0, stale: 0, dueSoonDays: 3, staleDays: 7 })
    if (url.includes('/me/notifications') || url.includes('/notifications/')) return json([])
    if (url.includes('/public')) return json({ appName: 'Project Management', loginType: 'Single', backgroundImageUrl: null, ssoProviders: [] })
    return json({ projectId: 'p', projectName: 'Portal do Cliente', start: null, finish: null, percentComplete: 0, tasks: [], columns: [] })
  })
  vi.stubGlobal('fetch', fetchMock)
  const { default: View } = await import('@/presentation/views/ProjectUpdatesView.vue')
  const router = createRouter({
    history: createMemoryHistory(),
    routes: [{ path: '/projetos/:id/acompanhamento/atualizacoes', component: View }, { path: '/projetos/:id/:view', component: { template: '<i/>' } }, { path: '/projetos', component: { template: '<i/>' } }, { path: '/configuracoes', component: { template: '<i/>' } }],
  })
  await router.push('/projetos/p/acompanhamento/atualizacoes')
  const w = mount(View, { global: { plugins: [router], stubs: { RouterLink: true } } })
  await flushPromises()
  return { w, fetchMock }
}

const repo = {
  name: 'portal', url: 'https://github.com/acme/portal', branch: '', provider: 'GitHub', status: 'Ok', message: null, connectionName: 'GitHub da empresa',
  lastPush: { at: new Date(Date.now() - 2 * 3_600_000).toISOString(), author: 'Ana Souza', branch: 'develop', message: 'ajusta tela', sha: 'abc1234' },
}

describe('Atualizações do projeto — repositórios', () => {
  it('mostra o painel com data, usuário e branch da última atualização', async () => {
    const { w, fetchMock } = await open([repo])
    expect(fetchMock.mock.calls.some((c) => String(c[0]).includes('/api/projects/p/repositories/activity'))).toBe(true)
    const panel = w.find('[data-test=repo-activity]')
    expect(panel.exists()).toBe(true)
    expect(panel.find('[data-test=repo-date]').text()).toContain('há 2 horas')
    expect(panel.find('[data-test=repo-author]').text()).toContain('Ana Souza')
    expect(panel.find('[data-test=repo-branch]').text()).toContain('develop')
  })

  it('mostra também o painel de vulnerabilidades dos repositórios', async () => {
    const { w, fetchMock } = await open([repo])
    expect(fetchMock.mock.calls.some((c) => String(c[0]).includes('/api/projects/p/repositories/vulnerabilities'))).toBe(true)
    expect(w.find('[data-test=vuln-panel]').exists()).toBe(true)
    expect(w.find('[data-test=vuln-kpi-High] strong').text()).toBe('2')
  })

  it('mostra o painel mesmo sem repositórios, orientando o cadastro', async () => {
    const { w } = await open([])
    expect(w.find('[data-test=repo-activity]').exists()).toBe(true)
    expect(w.find('[data-test=repo-empty]').text()).toContain('Nenhum repositório cadastrado')
  })

  it('o botão Atualizar da página consulta os repositórios de novo', async () => {
    const { w, fetchMock } = await open([repo])
    const calls = () => fetchMock.mock.calls.filter((c) => String(c[0]).includes('/repositories/activity')).length
    const before = calls()
    await w.find('[data-test=refresh]').trigger('click')
    await flushPromises()
    expect(calls()).toBeGreaterThan(before)
  })
})
