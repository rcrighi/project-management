import { flushPromises, mount } from '@vue/test-utils'
import { describe, expect, it, vi } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'
import { GetRepositoryActivity } from '@/application/sourceControl/RepositoryActivityUseCases'
import type { RepositoryActivity } from '@/domain/sourceControl/RepositoryActivity'
import { useRepositoryActivity } from '@/presentation/composables/useRepositoryActivity'

const ago = (ms: number) => new Date(Date.now() - ms).toISOString()
const HOUR = 3_600_000
const DAY = 24 * HOUR

const ok = (over: Partial<RepositoryActivity> = {}): RepositoryActivity => ({
  name: 'portal', url: 'https://github.com/acme/portal', branch: '', provider: 'GitHub', status: 'Ok', message: null, connectionName: 'GitHub da empresa',
  lastPush: { at: ago(3 * HOUR), author: 'Ana Souza', branch: 'feature/login', message: 'corrige login', sha: 'abc1234' }, ...over,
})

const json = (b: unknown, status = 200) => new Response(JSON.stringify(b), { status, headers: { 'Content-Type': 'application/json' } })

async function mountPanel(response: () => Response | Promise<Response>, alwaysShow = false) {
  const fetchMock = vi.fn().mockImplementation(async () => response())
  vi.stubGlobal('fetch', fetchMock)
  const { default: Panel } = await import('@/presentation/components/RepositoryActivityPanel.vue')
  const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/', component: { template: '<i/>' } }, { path: '/configuracoes', component: { template: '<i/>' } }] })
  await router.push('/')
  const w = mount(Panel, { props: { projectId: 'p1', alwaysShow }, global: { plugins: [router] } })
  await flushPromises()
  return { w, router, fetchMock }
}

describe('useRepositoryActivity', () => {
  it('carrega a atividade do projeto', async () => {
    const execute = vi.fn().mockResolvedValue([ok()])
    const state = useRepositoryActivity({ getRepositoryActivity: { execute } as unknown as GetRepositoryActivity }, 'p1')
    await state.load()
    expect(execute).toHaveBeenCalledWith('p1')
    expect(state.items.value).toHaveLength(1)
  })
  it('guarda a mensagem de erro e ignora respostas fora do formato', async () => {
    const failing = useRepositoryActivity({ getRepositoryActivity: { execute: vi.fn().mockRejectedValue(new Error('Serviço fora do ar')) } as unknown as GetRepositoryActivity }, 'p1')
    await failing.load()
    expect(failing.error.value).toBe('Serviço fora do ar')
    const odd = useRepositoryActivity({ getRepositoryActivity: { execute: vi.fn().mockResolvedValue({ foo: 1 }) } as unknown as GetRepositoryActivity }, 'p1')
    await odd.load()
    expect(odd.items.value).toEqual([])
  })
})

describe('RepositoryActivityPanel', () => {
  it('mostra data da última atualização, usuário e branch', async () => {
    const { w, fetchMock } = await mountPanel(() => json([ok()]))
    expect(fetchMock.mock.calls[0][0]).toContain('/api/projects/p1/repositories/activity')
    expect(w.find('[data-test=repo-row]').text()).toContain('portal')
    expect(w.find('[data-test=repo-date]').text()).toContain('há 3 horas')
    expect(w.find('[data-test=repo-author]').text()).toContain('Ana Souza')
    expect(w.find('[data-test=repo-branch]').text()).toContain('feature/login')
    expect(w.find('[data-test=repo-message]').text()).toContain('corrige login')
    expect(w.find('[data-test=repo-newest]').text()).toContain('portal')
    expect(w.find('[data-test=repo-level]').text()).toBe('Ativo')
  })

  it('resume quantos repositórios estão ativos, em atenção e parados', async () => {
    const at = (days: number) => ({ at: ago(days * DAY), author: 'Ana', branch: 'main', message: null, sha: null })
    const { w } = await mountPanel(() => json([
      ok({ name: 'a', lastPush: at(1) }), ok({ name: 'b', lastPush: at(2) }), ok({ name: 'c', lastPush: at(10) }), ok({ name: 'd', lastPush: at(45) }),
      ok({ name: 'e', status: 'NoConnection', lastPush: null, message: 'sem conexão' }),
    ]))
    const chips = w.find('[data-test=repo-summary]').text()
    expect(chips).toContain('2 ativos')
    expect(chips).toContain('1 em atenção')
    expect(chips).toContain('1 parado')
    expect(chips).toContain('1 sem dados')
    const levels = w.findAll('[data-test=repo-level]').map((l) => l.text())
    expect(levels).toEqual(['Ativo', 'Ativo', 'Sem envios recentes', 'Parado'])
  })

  it('destaca o tempo sem envio conforme a faixa', async () => {
    const { w } = await mountPanel(() => json([ok({ lastPush: { at: ago(20 * DAY), author: 'Bruno', branch: 'main', message: null, sha: null } })]))
    expect(w.find('[data-test=repo-level]').classes()).toContain('is-attention')
    expect(w.find('[data-test=repo-date] .rap-ago').classes()).toContain('is-attention')
  })

  it('explica quando não há conexão e leva às configurações', async () => {
    const { w, router } = await mountPanel(() => json([ok({ status: 'NoConnection', lastPush: null, connectionName: null, message: 'Nenhuma conexão ativa para bitbucket.org.' })]))
    expect(w.find('[data-test=repo-note]').text()).toContain('Nenhuma conexão ativa')
    expect(w.find('[data-test=repo-author]').exists()).toBe(false)
    await w.find('[data-test=repo-help] button').trigger('click')
    await flushPromises()
    expect(router.currentRoute.value.path).toBe('/configuracoes')
  })

  it('mostra o erro de um repositório sem esconder os outros', async () => {
    const { w } = await mountPanel(() => json([ok({ name: 'quebrado', status: 'Error', lastPush: null, message: 'Token recusado.' }), ok({ name: 'saudavel' })]))
    const rows = w.findAll('[data-test=repo-row]')
    expect(rows).toHaveLength(2)
    expect(rows[0].find('[data-test=repo-note]').classes()).toContain('rap-note--bad')
    expect(rows[1].find('[data-test=repo-author]').exists()).toBe(true)
  })

  it('fica oculto quando o projeto não tem repositórios', async () => {
    const { w } = await mountPanel(() => json([]))
    expect(w.find('[data-test=repo-activity]').exists()).toBe(false)
  })

  it('na página de atualizações explica que não há repositórios cadastrados', async () => {
    const { w } = await mountPanel(() => json([]), true)
    expect(w.find('[data-test=repo-activity]').exists()).toBe(true)
    expect(w.find('[data-test=repo-empty]').text()).toContain('Nenhum repositório cadastrado')
  })

  it('consulta de novo ao clicar em atualizar', async () => {
    const { w, fetchMock } = await mountPanel(() => json([ok()]))
    await w.find('[data-test=repo-refresh]').trigger('click')
    await flushPromises()
    expect(fetchMock).toHaveBeenCalledTimes(2)
  })

  it('mostra falha da consulta como alerta', async () => {
    const { w } = await mountPanel(() => json({ detail: 'Projeto não encontrado.' }, 404))
    expect(w.find('[data-test=repo-error]').text()).toContain('Projeto não encontrado')
  })
})
