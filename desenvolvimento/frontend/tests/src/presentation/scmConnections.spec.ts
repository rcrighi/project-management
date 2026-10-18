import { flushPromises, mount } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import { DeleteScmConnection, ListScmConnections, SaveScmConnection, TestScmConnection } from '@/application/sourceControl/ScmConnectionUseCases'
import type { ScmConnection, ScmConnectionInput, ScmTestResult } from '@/domain/sourceControl/ScmConnection'
import type { ScmConnectionRepository } from '@/domain/sourceControl/ScmConnectionRepository'
import ScmConnectionModal from '@/presentation/components/ScmConnectionModal.vue'
import { useScmConnections } from '@/presentation/composables/useScmConnections'

class FakeRepo implements ScmConnectionRepository {
  items: ScmConnection[] = []
  sent: ScmConnectionInput[] = []
  testResult: ScmTestResult = { ok: true, message: 'Conexão estabelecida como ana.', latencyMs: 12, account: 'ana' }
  private seq = 0
  private toItem(id: string, i: ScmConnectionInput): ScmConnection {
    return { id, name: i.name, provider: i.provider, baseUrl: i.baseUrl, username: i.username, organization: i.organization, hasToken: true, tokenHint: '…' + (i.token ?? '0000').slice(-4), active: i.active, updatedAt: '2026-10-18T00:00:00Z' }
  }
  async list() { return [...this.items] }
  async create(i: ScmConnectionInput) { this.sent.push(i); const c = this.toItem(String(++this.seq), i); this.items.push(c); return c }
  async update(id: string, i: ScmConnectionInput) { this.sent.push(i); const c = this.toItem(id, i); this.items = this.items.map((x) => (x.id === id ? c : x)); return c }
  async remove(id: string) { this.items = this.items.filter((x) => x.id !== id) }
  async test() { return this.testResult }
}

function setup() {
  const repo = new FakeRepo()
  const state = useScmConnections({
    listScmConnections: new ListScmConnections(repo),
    saveScmConnection: new SaveScmConnection(repo),
    deleteScmConnection: new DeleteScmConnection(repo),
    testScmConnection: new TestScmConnection(repo),
  })
  return { repo, state }
}

const input = (over: Partial<ScmConnectionInput> = {}): ScmConnectionInput => ({
  name: 'GitHub', provider: 'GitHub', baseUrl: null, username: null, organization: 'acme', token: 'ghp_abcd', active: true, ...over,
})

describe('useScmConnections', () => {
  it('cria, edita, testa e exclui conexões', async () => {
    const { repo, state } = setup()
    await state.load()
    expect(state.connections.value).toEqual([])

    expect(await state.save(null, input())).toBe(true)
    expect(state.notice.value).toBe('Conexão salva.')
    expect(state.connections.value).toHaveLength(1)

    const created = state.connections.value[0]
    expect(await state.save(created, input({ name: 'Renomeado', token: '' }))).toBe(true)
    expect(repo.sent[1].token).toBeNull() // token em branco mantém o atual
    expect(state.connections.value[0].name).toBe('Renomeado')

    await state.test(created.id)
    expect(state.results.value[created.id]).toMatchObject({ ok: true, account: 'ana' })

    expect(await state.remove(created.id)).toBe(true)
    expect(state.connections.value).toEqual([])
  })

  it('mostra o erro de validação sem chamar o repositório', async () => {
    const { repo, state } = setup()
    expect(await state.save(null, input({ name: '' }))).toBe(false)
    expect(state.error.value).toBe('O nome da conexão é obrigatório.')
    expect(repo.sent).toHaveLength(0)
  })
})

describe('ScmConnectionModal', () => {
  it('mostra os campos de cada serviço e emite os dados', async () => {
    const w = mount(ScmConnectionModal, { props: { open: true, connection: null }, global: { stubs: { Teleport: true } } })
    expect(w.find('[data-test="scm-username"]').exists()).toBe(false)

    await w.find('[data-test="scm-provider-Bitbucket"]').trigger('click')
    expect(w.find('[data-test="scm-username"]').exists()).toBe(true)

    await w.find('[data-test="scm-name"]').setValue('Bitbucket time')
    await w.find('[data-test="scm-username"]').setValue('ana')
    await w.find('[data-test="scm-token"]').setValue('app-pass')
    await w.find('form').trigger('submit')
    expect(w.emitted('save')![0][0]).toMatchObject({ name: 'Bitbucket time', provider: 'Bitbucket', username: 'ana', token: 'app-pass', active: true })
  })

  it('ao editar não exibe o token e avisa que em branco mantém o atual', async () => {
    const connection: ScmConnection = { id: '1', name: 'GH', provider: 'GitHub', baseUrl: null, username: null, organization: 'acme', hasToken: true, tokenHint: '…wxyz', active: true, updatedAt: '' }
    const w = mount(ScmConnectionModal, { props: { open: true, connection }, global: { stubs: { Teleport: true } } })
    await flushPromises()
    expect((w.find('[data-test="scm-token"]').element as HTMLInputElement).value).toBe('')
    expect(w.text()).toContain('manter …wxyz')
    expect((w.find('[data-test="scm-org"]').element as HTMLInputElement).value).toBe('acme')
  })
})
