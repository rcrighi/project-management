import { flushPromises, mount } from '@vue/test-utils'
import { describe, expect, it, vi } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'
import type { TaskImpact } from '@/domain/impacts/Impact'
import { addDays, todayISO } from '@/domain/schedules/dates'
import type { BoardColumnDef, ScheduleTask } from '@/domain/schedules/Schedule'
import ImpactsDialog from '@/presentation/components/ImpactsDialog.vue'
import TaskImpactsPanel from '@/presentation/components/TaskImpactsPanel.vue'

const TODAY = todayISO()
const d = (offset: number) => addDays(TODAY, offset)

const COLUMNS: BoardColumnDef[] = [
  { id: 'cn', name: 'New', color: '#b2b2b2', category: 'New', wipLimit: null, position: 0 },
  { id: 'cc', name: 'Closed', color: '#339933', category: 'Closed', wipLimit: null, position: 1 },
]

const impact = (over: Partial<TaskImpact> = {}): TaskImpact => ({
  id: 'i1', taskId: 't1', category: 'ClientApproval', severity: 'High', description: 'Cliente não aprovou o protótipo', delayDays: 3,
  resolved: false, createdAt: '2026-10-20T10:00:00Z', resolvedAt: null, createdBy: 'ana', ...over,
})

let n = 0
const task = (over: Partial<ScheduleTask> & { start: string; finish: string }): ScheduleTask => {
  n++
  return {
    id: `t${n}`, rowNumber: n, wbs: String(n), level: 0, name: `Tarefa ${n}`, durationDays: 5, percentComplete: 0, resourceNames: '', notes: '',
    isSummary: false, isMilestone: false, status: 'New', columnId: 'cn', predecessors: [], impacts: [], ...over,
  }
}

const q = <T extends HTMLElement>(sel: string) => document.querySelector<T>(sel)!
const set = (el: HTMLElement, value: string) => { (el as HTMLInputElement).value = value; el.dispatchEvent(new Event('input')); el.dispatchEvent(new Event('change')) }

describe('TaskImpactsPanel', () => {
  it('lista os impactos com motivo, severidade, dias, autor e situação', () => {
    const w = mount(TaskImpactsPanel, { props: { impacts: [impact(), impact({ id: 'i2', resolved: true, resolvedAt: '2026-10-21T10:00:00Z', description: 'Já tratado', category: 'Technical', severity: 'Low', delayDays: 0 })] } })
    const items = w.findAll('[data-test=impact-item]')
    expect(items).toHaveLength(2)
    expect(items[0].find('[data-test=impact-category]').text()).toBe('Aprovação ou retorno do cliente')
    expect(items[0].find('[data-test=impact-severity]').text()).toBe('Alta')
    expect(items[0].find('[data-test=impact-delay]').text()).toBe('+3 dias')
    expect(items[0].text()).toContain('ana')
    expect(items[1].find('[data-test=impact-resolved]').exists()).toBe(true)
    expect(items[1].find('[data-test=impact-delay]').exists()).toBe(false)
    expect(w.find('[data-test=impacts-open]').text()).toBe('1 em aberto')
  })

  it('sem impactos mostra o estado vazio', () => {
    const w = mount(TaskImpactsPanel, { props: { impacts: [] } })
    expect(w.find('[data-test=impacts-empty]').exists()).toBe(true)
    expect(w.find('[data-test=impacts-open]').text()).toBe('Nenhum em aberto')
  })

  it('registra um novo impacto e limpa o formulário', async () => {
    const w = mount(TaskImpactsPanel, { props: { impacts: [] } })
    await w.find('[data-test=impact-form-category]').setValue('cat:Resources')
    await w.find('[data-test=impact-form-sev-High]').setValue(true)
    await w.find('[data-test=impact-form-days]').setValue(4)
    await w.find('[data-test=impact-form-description]').setValue('Dois desenvolvedores de férias')
    await w.find('[data-test=impact-submit]').trigger('click')

    expect(w.emitted('add')![0]).toEqual([{ category: 'Resources', reason: null, severity: 'High', description: 'Dois desenvolvedores de férias', delayDays: 4 }])
    expect((w.find('[data-test=impact-form-description]').element as HTMLTextAreaElement).value).toBe('')
  })

  it('gerencia os motivos do projeto num painel: adicionar, editar e remover', async () => {
    const w = mount(TaskImpactsPanel, { attachTo: document.body, props: { impacts: [], reasons: [{ id: 'r1', name: 'Greve de transportes' }] } })
    expect(document.querySelector('[data-test=reasons-modal]')).toBeNull()
    await w.find('[data-test=reasons-toggle]').trigger('click')
    const q = (sel: string) => document.querySelector<HTMLElement>(sel)!
    const type = (sel: string, v: string) => { const el = q(sel) as HTMLInputElement; el.value = v; el.dispatchEvent(new Event('input')) }

    type('[data-test=reason-new]', '  Falta de licença  ')
    await w.vm.$nextTick()
    q('[data-test=reason-add]').click()
    await w.vm.$nextTick()
    expect(w.emitted('reason-add')![0]).toEqual(['Falta de licença'])

    q('[data-test=reason-edit]').click()
    await w.vm.$nextTick()
    type('[data-test=reason-edit-input]', 'Paralisação')
    await w.vm.$nextTick()
    q('[data-test=reason-edit-save]').click()
    expect(w.emitted('reason-update')![0]).toEqual(['r1', 'Paralisação'])

    await w.vm.$nextTick()
    q('[data-test=reason-remove]').click()
    await w.vm.$nextTick()
    q('[data-test=reason-remove-confirm]').click()
    expect(w.emitted('reason-remove')![0]).toEqual(['r1'])

    q('[data-test=reasons-close]').click()
    await w.vm.$nextTick()
    expect(document.querySelector('[data-test=reasons-modal]')).toBeNull()

    await w.find('[data-test=impact-form-category]').setValue('reason:Greve de transportes')
    await w.find('[data-test=impact-form-description]').setValue('Equipe sem transporte')
    await w.find('[data-test=impact-submit]').trigger('click')
    expect(w.emitted('add')![0]).toEqual([{ category: 'Other', reason: 'Greve de transportes', severity: 'Medium', description: 'Equipe sem transporte', delayDays: 0 }])
    w.unmount()
  })

  it('mostra o motivo personalizado no lugar da categoria', () => {
    const w = mount(TaskImpactsPanel, { props: { impacts: [impact({ category: 'Other', reason: 'Greve de transportes' })] } })
    expect(w.find('[data-test=impact-category]').text()).toBe('Greve de transportes')
  })

  it('edita um impacto existente preservando a situação de resolvido', async () => {
    const w = mount(TaskImpactsPanel, { props: { impacts: [impact({ resolved: true })] } })
    await w.find('[data-test=impact-edit]').trigger('click')
    expect((w.find('[data-test=impact-form-description]').element as HTMLTextAreaElement).value).toBe('Cliente não aprovou o protótipo')
    await w.find('[data-test=impact-form-description]').setValue('Cliente aprovou com ressalvas')
    await w.find('[data-test=impact-submit]').trigger('click')

    expect(w.emitted('update')![0]).toEqual(['i1', { category: 'ClientApproval', reason: null, severity: 'High', description: 'Cliente aprovou com ressalvas', delayDays: 3 }, true])
    expect(w.emitted('add')).toBeUndefined()
  })

  it('cancelar a edição volta ao modo de criação', async () => {
    const w = mount(TaskImpactsPanel, { props: { impacts: [impact()] } })
    await w.find('[data-test=impact-edit]').trigger('click')
    expect(w.text()).toContain('Editar impacto')
    await w.find('[data-test=impact-cancel]').trigger('click')
    expect(w.text()).toContain('Novo impacto')
    expect(w.find('[data-test=impact-cancel]').exists()).toBe(false)
  })

  it('resolver, reabrir e excluir emitem os eventos certos', async () => {
    const w = mount(TaskImpactsPanel, { props: { impacts: [impact(), impact({ id: 'i2', resolved: true })] } })
    const items = w.findAll('[data-test=impact-item]')
    expect(items[0].find('[data-test=impact-toggle]').text()).toBe('Marcar como resolvido')
    expect(items[1].find('[data-test=impact-toggle]').text()).toBe('Reabrir')
    await items[0].find('[data-test=impact-toggle]').trigger('click')
    await items[1].find('[data-test=impact-toggle]').trigger('click')
    await items[0].find('[data-test=impact-remove]').trigger('click')

    const updates = w.emitted('update')!
    expect([updates[0][0], updates[0][2]]).toEqual(['i1', true])
    expect([updates[1][0], updates[1][2]]).toEqual(['i2', false])
    expect(w.emitted('remove')![0]).toEqual(['i1'])
  })

  it('mostra o erro recebido e bloqueia os botões enquanto salva', () => {
    const w = mount(TaskImpactsPanel, { props: { impacts: [impact()], error: 'Descreva o impacto.', saving: true } })
    expect(w.find('[data-test=impact-error]').text()).toBe('Descreva o impacto.')
    expect(w.find('[data-test=impact-submit]').attributes('disabled')).toBeDefined()
    expect(w.find('[data-test=impact-remove]').attributes('disabled')).toBeDefined()
  })
})

describe('ImpactsDialog', () => {
  it('mostra a atividade, repassa os eventos com o id da tarefa e fecha', async () => {
    const t = task({ start: d(0), finish: d(3), name: 'Integrar pagamentos', impacts: [impact()] })
    const w = mount(ImpactsDialog, { props: { open: true, task: t }, attachTo: document.body })
    expect(q('[data-test=impacts-dialog-title]').textContent).toBe('Integrar pagamentos')

    set(q('[data-test=impact-form-description]'), 'Fornecedor atrasou a entrega')
    q<HTMLButtonElement>('[data-test=impact-submit]').click()
    expect(w.emitted('add')![0][0]).toBe(t.id)
    expect(w.emitted('add')![0][1]).toMatchObject({ description: 'Fornecedor atrasou a entrega' })

    q<HTMLButtonElement>('[data-test=impact-remove]').click()
    expect(w.emitted('remove')![0]).toEqual(['i1'])
    q<HTMLButtonElement>('[data-test=impacts-dialog-close]').click()
    expect(w.emitted('close')).toHaveLength(1)
    w.unmount()
  })

  it('fechado ou sem tarefa não renderiza nada', () => {
    const w = mount(ImpactsDialog, { props: { open: false, task: null }, attachTo: document.body })
    expect(document.querySelector('[data-test=impacts-dialog]')).toBeNull()
    w.unmount()
  })
})

// ---- integração nas telas ----
const json = (b: unknown, status = 200) => new Response(JSON.stringify(b), { status, headers: { 'Content-Type': 'application/json' } })
const schedule = (tasks: ScheduleTask[]) => ({ projectId: 'p', projectName: 'Portal', start: null, finish: null, percentComplete: 0, tasks, columns: COLUMNS })

function stubApi(tasks: ScheduleTask[], onWrite?: (url: string, init: RequestInit) => Response | undefined) {
  const fetchMock = vi.fn().mockImplementation(async (url: string, init?: RequestInit) => {
    if (init && init.method && init.method !== 'GET') {
      const custom = onWrite?.(url, init)
      if (custom) return custom
    }
    if (url.includes('/dashboard/history')) return json([])
    if (url.includes('/public')) return json({ appName: 'Project Management', loginType: 'Single', backgroundImageUrl: null, ssoProviders: [] })
    if (url.endsWith('/checklist')) return json([])
    return json(schedule(tasks))
  })
  vi.stubGlobal('fetch', fetchMock)
  return fetchMock
}

async function openView(path: string, load: () => Promise<{ default: object }>) {
  const { default: View } = await load()
  const router = createRouter({
    history: createMemoryHistory(),
    routes: [{ path: '/projetos/:id/board', component: View }, { path: '/projetos/:id/cronograma', component: View }, { path: '/projetos/:id/dashboard', component: View }, { path: '/projetos', component: { template: '<i/>' } }],
  })
  await router.push(path)
  const w = mount(View, { global: { plugins: [router], stubs: { RouterLink: true } }, attachTo: document.body })
  await flushPromises()
  return w
}

describe('Board — impactos', () => {
  it('o card mostra o selo com a quantidade de impactos em aberto', async () => {
    n = 0
    stubApi([task({ name: 'Com impacto', start: d(0), finish: d(4), impacts: [impact(), impact({ id: 'i2', resolved: true })] }), task({ name: 'Sem impacto', start: d(0), finish: d(4) })])
    const w = await openView('/projetos/p/board', () => import('@/presentation/views/BoardView.vue'))
    const cards = w.findAll('[data-test=card]')
    expect(cards[0].find('[data-test=card-impact]').text()).toBe('1')
    expect(cards[1].find('[data-test=card-impact]').exists()).toBe(false)
    w.unmount()
    vi.unstubAllGlobals()
  })

  it('registra um impacto pelo detalhe do card e atualiza o selo', async () => {
    n = 0
    const base = [task({ name: 'Tarefa A', start: d(0), finish: d(4) })]
    const withImpact = [{ ...base[0], impacts: [impact({ taskId: base[0].id, description: 'Falta ambiente' })] }]
    const fetchMock = stubApi(base, (url, init) => (init.method === 'POST' && url.endsWith('/impacts') ? json(schedule(withImpact)) : undefined))
    const w = await openView('/projetos/p/board', () => import('@/presentation/views/BoardView.vue'))

    await w.find('[data-test=card]').trigger('click')
    expect(document.querySelector('[data-test=impacts-panel]')).not.toBeNull()
    set(q('[data-test=impact-form-description]'), 'Falta ambiente')
    q<HTMLButtonElement>('[data-test=impact-submit]').click()
    await flushPromises()

    const post = fetchMock.mock.calls.find((c) => c[1]?.method === 'POST' && String(c[0]).endsWith('/impacts'))!
    expect(post[0]).toBe(`/api/projects/p/schedule/tasks/${base[0].id}/impacts`)
    expect(JSON.parse(post[1].body)).toMatchObject({ description: 'Falta ambiente', category: 'Dependency', severity: 'Medium', delayDays: 0 })
    expect(w.find('[data-test=card-impact]').text()).toBe('1')
    expect(document.querySelectorAll('[data-test=impact-item]')).toHaveLength(1)
    w.unmount()
    vi.unstubAllGlobals()
  })
})

describe('Cronograma — impactos', () => {
  it('mostra o indicador na linha e abre o diálogo; o botão da barra depende da seleção', async () => {
    n = 0
    stubApi([task({ name: 'A', start: d(0), finish: d(4), impacts: [impact()] }), task({ name: 'B', start: d(0), finish: d(4) })])
    const w = await openView('/projetos/p/cronograma', () => import('@/presentation/views/ScheduleView.vue'))

    expect(w.findAll('[data-test=impact-flag]')).toHaveLength(1)
    expect((w.find('[data-test=open-impacts]').element as HTMLButtonElement).disabled).toBe(true)

    await w.find('[data-test=impact-flag]').trigger('click')
    expect(q('[data-test=impacts-dialog-title]').textContent).toBe('A')
    q<HTMLButtonElement>('[data-test=impacts-dialog-close]').click()
    await flushPromises()

    await w.findAll('[data-test=task-row]')[1].trigger('click')
    expect((w.find('[data-test=open-impacts]').element as HTMLButtonElement).disabled).toBe(false)
    await w.find('[data-test=open-impacts]').trigger('click')
    expect(q('[data-test=impacts-dialog-title]').textContent).toBe('B')
    w.unmount()
    vi.unstubAllGlobals()
  })
})

describe('Dashboard — motivos de atraso', () => {
  const overdueTasks = () => {
    n = 0
    return [
      task({ name: 'Atrasada com motivo', start: d(-12), finish: d(-3), percentComplete: 40, impacts: [impact({ taskId: 't1', description: 'Cliente não aprovou', delayDays: 5 })] }),
      task({ name: 'Atrasada sem motivo', start: d(-12), finish: d(-3), percentComplete: 20 }),
      task({ name: 'Em dia', start: d(-2), finish: d(15), percentComplete: 30 }),
    ]
  }

  it('lista o motivo dentro da tarefa atrasada e avisa quando não há motivo registrado', async () => {
    stubApi(overdueTasks())
    const w = await openView('/projetos/p/dashboard', () => import('@/presentation/views/ProjectDashboardView.vue'))
    const rows = w.findAll('[data-test=overdue-row]')
    expect(rows).toHaveLength(2)
    const withReason = rows.find((r) => r.text().includes('Atrasada com motivo'))!
    expect(withReason.find('[data-test=row-impacts]').text()).toContain('Aprovação ou retorno do cliente')
    expect(withReason.find('[data-test=row-impacts]').text()).toContain('Cliente não aprovou')
    expect(withReason.find('[data-test=row-impacts]').text()).toContain('+5d')
    expect(withReason.find('[data-test=row-add-impact]').text()).toBe('Gerenciar impactos')
    const without = rows.find((r) => r.text().includes('Atrasada sem motivo'))!
    expect(without.find('[data-test=no-reason]').exists()).toBe(true)
    expect(without.find('[data-test=row-add-impact]').text()).toBe('Registrar impacto')
    w.unmount()
    vi.unstubAllGlobals()
  })

  it('resume os motivos por categoria e conta as atrasadas sem motivo', async () => {
    stubApi(overdueTasks())
    const w = await openView('/projetos/p/dashboard', () => import('@/presentation/views/ProjectDashboardView.vue'))
    expect(w.find('[data-test=impacts-open]').text()).toBe('1')
    expect(w.find('[data-test=impacts-days]').text()).toBe('5')
    expect(w.find('[data-test=impacts-unexplained]').text()).toBe('1')
    const reasons = w.findAll('[data-test=reason-row]')
    expect(reasons).toHaveLength(1)
    expect(reasons[0].text()).toContain('Aprovação ou retorno do cliente')
    expect(reasons[0].text()).toContain('+5d')
    w.unmount()
    vi.unstubAllGlobals()
  })

  it('sem impactos mostra a orientação para registrar os motivos', async () => {
    n = 0
    stubApi([task({ name: 'Em dia', start: d(-2), finish: d(15), percentComplete: 30 })])
    const w = await openView('/projetos/p/dashboard', () => import('@/presentation/views/ProjectDashboardView.vue'))
    expect(w.find('[data-test=reasons-none]').exists()).toBe(true)
    expect(w.find('[data-test=reason-row]').exists()).toBe(false)
    w.unmount()
    vi.unstubAllGlobals()
  })

  it('registra o motivo pelo dashboard e recarrega os dados', async () => {
    const tasks = overdueTasks()
    const updated = tasks.map((t) => (t.name === 'Atrasada sem motivo' ? { ...t, impacts: [impact({ id: 'n', taskId: t.id, description: 'Equipe reduzida', category: 'Resources' })] } : t))
    let saved = false
    const fetchMock = stubApi(tasks, (url, init) => {
      if (init.method === 'POST' && url.endsWith('/impacts')) { saved = true; return json(schedule(updated)) }
    })
    fetchMock.mockImplementation(async (url: string, init?: RequestInit) => {
      if (init?.method === 'POST' && String(url).endsWith('/impacts')) { saved = true; return json(schedule(updated)) }
      if (String(url).includes('/dashboard/history')) return json([])
      if (String(url).includes('/public')) return json({ appName: 'Project Management', loginType: 'Single', backgroundImageUrl: null, ssoProviders: [] })
      if (String(url).endsWith('/checklist')) return json([])
      return json(schedule(saved ? updated : tasks))
    })
    const w = await openView('/projetos/p/dashboard', () => import('@/presentation/views/ProjectDashboardView.vue'))

    const target = w.findAll('[data-test=overdue-row]').find((r) => r.text().includes('Atrasada sem motivo'))!
    await target.find('[data-test=row-add-impact]').trigger('click')
    expect(q('[data-test=impacts-dialog-title]').textContent).toBe('Atrasada sem motivo')
    set(q('[data-test=impact-form-category]'), 'cat:Resources')
    set(q('[data-test=impact-form-description]'), 'Equipe reduzida')
    q<HTMLButtonElement>('[data-test=impact-submit]').click()
    await flushPromises()

    expect(w.find('[data-test=impacts-unexplained]').text()).toBe('0')
    expect(w.find('[data-test=impacts-open]').text()).toBe('2')
    expect(w.findAll('[data-test=reason-row]')).toHaveLength(2)
    w.unmount()
    vi.unstubAllGlobals()
  })
})
