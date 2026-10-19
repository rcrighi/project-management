import { flushPromises, mount } from '@vue/test-utils'
import { describe, expect, it, vi } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'
import BoardSettingsDialog from '@/presentation/components/BoardSettingsDialog.vue'
import TaskDialog from '@/presentation/components/TaskDialog.vue'
import type { BoardColumnDef, ScheduleTask } from '@/domain/schedules/Schedule'

const COLUMNS: BoardColumnDef[] = [
  { id: 'cn', name: 'New', color: '#b2b2b2', category: 'New', wipLimit: null, position: 0 },
  { id: 'ca', name: 'Active', color: '#007acc', category: 'Active', wipLimit: null, position: 1 },
  { id: 'cr', name: 'Resolved', color: '#ff9d00', category: 'Resolved', wipLimit: null, position: 2 },
  { id: 'cc', name: 'Closed', color: '#339933', category: 'Closed', wipLimit: null, position: 3 },
]

const task = (n: number, over: Partial<ScheduleTask> = {}): ScheduleTask => ({
  id: `t${n}`, rowNumber: n, wbs: String(n), level: 0, name: `Tarefa ${n}`, durationDays: 2,
  start: '2026-10-19', finish: '2026-10-20', percentComplete: 0, resourceNames: '', notes: '',
  isSummary: false, isMilestone: false, status: 'New', columnId: 'cn', predecessors: [], ...over,
})

const tasks = [
  task(1, { isSummary: true, name: 'Fase A', durationDays: 4 }),
  task(2, { level: 1, resourceNames: 'Ana Souza', status: 'Active', columnId: 'ca', percentComplete: 40 }),
  task(3, { level: 1 }),
  task(4, { name: 'Solta', status: 'Closed', columnId: 'cc', percentComplete: 100 }),
]

const json = (b: unknown, status = 200) => new Response(JSON.stringify(b), { status, headers: { 'Content-Type': 'application/json' } })
const schedule = (list: ScheduleTask[], columns: BoardColumnDef[] = COLUMNS) => ({ projectId: 'p', projectName: 'Portal', start: '2026-10-19', finish: '2026-10-20', percentComplete: 0, tasks: list, columns })

async function open(initial = tasks, responder?: (url: string, init?: RequestInit) => Response | undefined) {
  const fetchMock = vi.fn().mockImplementation(async (url: string, init?: RequestInit) => {
    const custom = responder?.(url, init)
    if (custom) return custom
    if (url.includes('/public')) return json({ appName: 'Project Management', loginType: 'Single', backgroundImageUrl: null, ssoProviders: [] })
    if (url.endsWith('/checklist')) return json([])
    return json(schedule(initial))
  })
  vi.stubGlobal('fetch', fetchMock)
  const { default: BoardView } = await import('@/presentation/views/BoardView.vue')
  const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/projetos/:id/board', component: BoardView }, { path: '/projetos/:id/cronograma', component: { template: '<i/>' } }, { path: '/projetos', component: { template: '<i/>' } }] })
  await router.push('/projetos/p/board')
  const w = mount(BoardView, { global: { plugins: [router], stubs: { RouterLink: true } }, attachTo: document.body })
  await flushPromises()
  return { w, fetchMock, router }
}

describe('BoardView', () => {
  it('distribui as tarefas-folha nas quatro colunas, com contagem', async () => {
    const { w } = await open()
    expect(w.find('[data-test=project-name]').text()).toBe('Portal')
    expect(w.findAll('[data-test=card]')).toHaveLength(3) // o resumo não vira card
    expect(w.find('[data-test=col-New] [data-test=col-count]').text()).toBe('1')
    expect(w.find('[data-test=col-Active] [data-test=card-title]').text()).toBe('Tarefa 2')
    expect(w.find('[data-test=col-Closed] [data-test=card-title]').text()).toBe('Solta')
    expect(w.find('[data-test=col-Resolved]').text()).toContain('Nenhum item')
    expect(w.find('[data-test=count]').text()).toBe('3 itens')
    expect(w.find('[data-test=col-Active]').text()).toContain('Fase A')   // item pai no card
    expect(w.find('[data-test=col-Active]').text()).toContain('AS')       // avatar do responsável
    w.unmount()
    vi.unstubAllGlobals()
  })

  it('filtra por texto, item pai e responsável, e limpa os filtros', async () => {
    const { w } = await open()
    await w.find('[data-test=search]').setValue('solta')
    expect(w.findAll('[data-test=card]')).toHaveLength(1)
    await w.find('[data-test=clear-filters]').trigger('click')
    expect(w.findAll('[data-test=card]')).toHaveLength(3)

    await w.find('[data-test=filter-parent]').setValue('t1')
    expect(w.findAll('[data-test=card]')).toHaveLength(2)
    await w.find('[data-test=filter-assignee]').setValue('Ana Souza')
    expect(w.findAll('[data-test=card]')).toHaveLength(1)
    w.unmount()
    vi.unstubAllGlobals()
  })

  it('arrastar um card para outra coluna chama a API de estado', async () => {
    const { w, fetchMock } = await open(tasks, (url, init) => {
      if (init?.method === 'PUT' && url.endsWith('/status')) return json(schedule(tasks.map((t) => (t.id === 't3' ? { ...t, status: 'Resolved' as const, columnId: 'cr' } : t))))
    })
    const card = w.findAll('[data-test=card]').find((c) => c.text().includes('Tarefa 3'))!
    await card.trigger('dragstart')
    await w.find('[data-test=col-Resolved]').trigger('drop')
    await flushPromises()

    const put = fetchMock.mock.calls.find((c) => c[1]?.method === 'PUT')!
    expect(put[0]).toBe('/api/projects/p/schedule/tasks/t3/status')
    expect(JSON.parse(put[1].body)).toEqual({ columnId: 'cr' })
    expect(w.find('[data-test=col-Resolved] [data-test=card-title]').text()).toBe('Tarefa 3')
    w.unmount()
    vi.unstubAllGlobals()
  })

  it('se a API recusar o movimento, o card volta e o erro aparece', async () => {
    const { w } = await open(tasks, (url, init) => {
      if (init?.method === 'PUT') return json({ detail: 'Tarefas-resumo não têm estado.' }, 400)
    })
    const card = w.findAll('[data-test=card]').find((c) => c.text().includes('Tarefa 3'))!
    await card.trigger('dragstart')
    await w.find('[data-test=col-Closed]').trigger('drop')
    await flushPromises()
    expect(w.find('[data-test=error]').text()).toBe('Tarefas-resumo não têm estado.')
    expect(w.find('[data-test=col-New]').text()).toContain('Tarefa 3')
    w.unmount()
    vi.unstubAllGlobals()
  })

  it('"New item" cria a tarefa na coluna New', async () => {
    const created = [...tasks, task(5, { name: 'Nova história' })]
    const { w, fetchMock } = await open(tasks, (url, init) => {
      if (init?.method === 'POST' && url.endsWith('/tasks')) return json(schedule(created))
    })
    await w.find('[data-test=new-item]').trigger('click')
    const input = w.find('[data-test=new-input]')
    await input.setValue('Nova história')
    await input.trigger('keydown.enter')
    await flushPromises()

    const post = fetchMock.mock.calls.find((c) => c[1]?.method === 'POST')!
    expect(JSON.parse(post[1].body)).toMatchObject({ name: 'Nova história', durationDays: 1, afterTaskId: 't4' }) // após a última tarefa de nível 0
    expect(w.find('[data-test=col-New]').text()).toContain('Nova história')
    w.unmount()
    vi.unstubAllGlobals()
  })

  it('com filtro de item pai, o novo item entra dentro dele', async () => {
    const { w, fetchMock } = await open(tasks, (url, init) => {
      if (init?.method === 'POST') return json(schedule(tasks))
    })
    await w.find('[data-test=filter-parent]').setValue('t1')
    await w.find('[data-test=new-item]').trigger('click')
    const input = w.find('[data-test=new-input]')
    await input.setValue('Filha')
    await input.trigger('keydown.enter')
    await flushPromises()
    const post = fetchMock.mock.calls.find((c) => c[1]?.method === 'POST')!
    expect(JSON.parse(post[1].body).afterTaskId).toBe('t3')
    w.unmount()
    vi.unstubAllGlobals()
  })

  it('abre os detalhes, edita e salva pela API de atualização', async () => {
    const { w, fetchMock } = await open(tasks, (url, init) => {
      if (init?.method === 'PUT' && url.includes('/tasks/t2') && !url.endsWith('/status')) return json(schedule(tasks))
    })
    await w.findAll('[data-test=card]').find((c) => c.text().includes('Tarefa 2'))!.trigger('click')
    expect(document.querySelector('[data-test=task-dialog]')).not.toBeNull()
    expect(document.body.textContent).toContain('Tarefa #2')

    const q = <T extends HTMLElement>(sel: string) => document.querySelector<T>(sel)!
    q<HTMLInputElement>('[data-test=dialog-name]').value = 'Renomeada'
    q<HTMLInputElement>('[data-test=dialog-name]').dispatchEvent(new Event('input'))
    q<HTMLTextAreaElement>('[data-test=dialog-notes]').value = 'Critério de aceite'
    q<HTMLTextAreaElement>('[data-test=dialog-notes]').dispatchEvent(new Event('input'))
    q<HTMLFormElement>('form.wi').dispatchEvent(new Event('submit'))
    await flushPromises()

    const put = fetchMock.mock.calls.find((c) => c[1]?.method === 'PUT' && String(c[0]).endsWith('/tasks/t2'))!
    expect(JSON.parse(put[1].body)).toMatchObject({ name: 'Renomeada', notes: 'Critério de aceite', resourceNames: 'Ana Souza', percentComplete: 40 })
    expect(document.querySelector('[data-test=task-dialog]')).toBeNull()
    w.unmount()
    vi.unstubAllGlobals()
  })

  it('valores inválidos no detalhe mostram o erro dentro do diálogo', async () => {
    const { w } = await open()
    await w.findAll('[data-test=card]')[0].trigger('click')
    const dur = document.querySelector<HTMLInputElement>('[data-test=dialog-duration]')!
    dur.value = 'abc'
    dur.dispatchEvent(new Event('input'))
    document.querySelector<HTMLFormElement>('form.wi')!.dispatchEvent(new Event('submit'))
    await flushPromises()
    expect(document.querySelector('[data-test=dialog-error]')!.textContent).toContain('Duração inválida')
    expect(document.querySelector('[data-test=task-dialog]')).not.toBeNull()
    w.unmount()
    vi.unstubAllGlobals()
  })

  it('alternar entre Board e Cronograma', async () => {
    const { w, router } = await open()
    await w.find('[data-test=to-schedule]').trigger('click')
    await flushPromises()
    expect(router.currentRoute.value.path).toBe('/projetos/p/cronograma')
    w.unmount()
    vi.unstubAllGlobals()
  })

  it('mostra erro de carregamento', async () => {
    const { w } = await open(tasks, (url) => (url.includes('/schedule') ? json({ detail: 'Projeto não encontrado.' }, 404) : undefined))
    expect(w.find('[data-test=load-error]').text()).toBe('Projeto não encontrado.')
    w.unmount()
    vi.unstubAllGlobals()
  })
})

describe('TaskDialog', () => {
  it('troca o estado imediatamente e permite excluir', async () => {
    const w = mount(TaskDialog, { props: { open: true, task: task(1), columns: COLUMNS, parentName: 'Fase' }, attachTo: document.body })
    const sel = document.querySelector<HTMLSelectElement>('[data-test=dialog-status]')!
    expect(Array.from(sel.options).map((o) => o.text)).toEqual(['New', 'Active', 'Resolved', 'Closed'])
    sel.value = 'cr'
    sel.dispatchEvent(new Event('change'))
    document.querySelector<HTMLButtonElement>('[data-test=dialog-delete]')!.click()
    expect(w.emitted('column')?.[0]).toEqual(['cr'])
    expect(w.emitted('delete')).toHaveLength(1)
    w.unmount()
  })
})

describe('Board — configuração de colunas', () => {
  const custom: BoardColumnDef[] = [
    { id: 'cn', name: 'Backlog', color: '#b2b2b2', category: 'New', wipLimit: null, position: 0 },
    { id: 'ca', name: 'Fazendo', color: '#007acc', category: 'Active', wipLimit: 1, position: 1 },
    { id: 'cc', name: 'Feito', color: '#339933', category: 'Closed', wipLimit: null, position: 2 },
  ]

  it('mostra as colunas configuradas e sinaliza o limite (WIP) excedido', async () => {
    const list = [task(1, { status: 'Active', columnId: 'ca' }), task(2, { status: 'Active', columnId: 'ca' }), task(3)]
    const { w } = await open(list, (url) => (url.includes('/schedule') ? json(schedule(list, custom)) : undefined))
    expect(w.findAll('section.col')).toHaveLength(3)
    expect(w.find('[data-test=col-Fazendo] [data-test=col-count]').text()).toBe('2/1')
    expect(w.find('[data-test=col-Fazendo] [data-test=col-count]').classes()).toContain('is-over-limit')
    expect(w.find('[data-test=col-Backlog] [data-test=col-count]').text()).toBe('1')
    expect(w.find('[data-test=col-Backlog] [data-test=new-item]').exists()).toBe(true) // "New item" na primeira coluna
    w.unmount()
    vi.unstubAllGlobals()
  })

  it('o botão abre a configuração; salvar envia colunas e fecha', async () => {
    const { w, fetchMock } = await open(tasks, (url, init) => {
      if (init?.method === 'PUT' && url.endsWith('/board/columns')) return json(schedule(tasks, custom))
    })
    await w.find('[data-test=board-settings-open]').trigger('click')
    expect(document.querySelector('[data-test=board-settings]')).not.toBeNull()
    expect(document.querySelectorAll('[data-test=column-row]')).toHaveLength(4)

    const first = document.querySelector<HTMLInputElement>('[data-test=col-name]')!
    first.value = 'Backlog'
    first.dispatchEvent(new Event('input'))
    document.querySelector<HTMLFormElement>('form.bs')!.dispatchEvent(new Event('submit'))
    await flushPromises()

    const put = fetchMock.mock.calls.find((c) => c[1]?.method === 'PUT' && String(c[0]).endsWith('/board/columns'))!
    expect(put[0]).toBe('/api/projects/p/board/columns')
    const body = JSON.parse(put[1].body)
    expect(body.columns[0]).toMatchObject({ id: 'cn', name: 'Backlog', category: 'New' })
    expect(body.columns).toHaveLength(4)
    expect(document.querySelector('[data-test=board-settings]')).toBeNull()
    expect(w.findAll('section.col')).toHaveLength(3) // refletiu o que a API devolveu
    w.unmount()
    vi.unstubAllGlobals()
  })

  it('erro de validação do servidor aparece no diálogo e ele continua aberto', async () => {
    const { w } = await open(tasks, (url, init) => {
      if (init?.method === 'PUT' && url.endsWith('/board/columns')) return json({ detail: 'Já existe uma coluna chamada "Active".' }, 400)
    })
    await w.find('[data-test=board-settings-open]').trigger('click')
    document.querySelector<HTMLFormElement>('form.bs')!.dispatchEvent(new Event('submit'))
    await flushPromises()
    expect(document.querySelector('[data-test=settings-error]')!.textContent).toBe('Já existe uma coluna chamada "Active".')
    expect(document.querySelector('[data-test=board-settings]')).not.toBeNull()
    w.unmount()
    vi.unstubAllGlobals()
  })
})

describe('BoardSettingsDialog', () => {
  const mount2 = (props: Partial<InstanceType<typeof BoardSettingsDialog>['$props']> = {}) =>
    mount(BoardSettingsDialog, { props: { open: true, columns: COLUMNS, cardCounts: { ca: 2 }, ...props }, attachTo: document.body })
  const q = <T extends HTMLElement>(sel: string) => document.querySelector<T>(sel)!
  const all = <T extends HTMLElement>(sel: string) => Array.from(document.querySelectorAll<T>(sel))
  const submit = async () => { q<HTMLFormElement>('form.bs').dispatchEvent(new Event('submit')); await flushPromises() }

  it('adiciona coluna nova, reordena e envia na ordem exibida', async () => {
    const w = mount2()
    q('[data-test=col-add]').click()
    await flushPromises()
    expect(all('[data-test=column-row]')).toHaveLength(5)
    all<HTMLButtonElement>('[data-test=col-up]')[4].click()   // nova coluna sobe uma posição
    await flushPromises()
    await submit()

    const [columns] = w.emitted('save')![0] as [Array<{ id: string | null; name: string }>]
    expect(columns.map((c) => c.name)).toEqual(['New', 'Active', 'Resolved', 'Coluna 5', 'Closed'])
    expect(columns[3].id).toBeNull()
    w.unmount()
  })

  it('o limite WIP vazio vira nulo e o preenchido vira número', async () => {
    const w = mount2()
    const wips = all<HTMLInputElement>('[data-test=col-wip]')
    wips[1].value = '3'
    wips[1].dispatchEvent(new Event('input'))
    wips[0].value = '4'
    wips[0].dispatchEvent(new Event('input'))
    wips[0].value = ''
    wips[0].dispatchEvent(new Event('input'))
    await submit()
    const [columns] = w.emitted('save')![0] as [Array<{ wipLimit: number | null }>]
    expect(columns.map((c) => c.wipLimit)).toEqual([null, 3, null, null])
    w.unmount()
  })

  it('excluir coluna com cards pede o destino e envia o reassign; dá para desfazer', async () => {
    const w = mount2({ cardCounts: { cr: 2 } })
    all<HTMLButtonElement>('[data-test=col-delete]')[2].click()   // Resolved (2 cards)
    await flushPromises()
    expect(all('[data-test=column-row]')).toHaveLength(3)
    expect(q('[data-test=removed-list]').textContent).toContain('Mover 2 cards para')

    const target = q<HTMLSelectElement>('[data-test=removed-target]')
    target.value = 'cn'
    target.dispatchEvent(new Event('change'))
    await submit()
    expect(w.emitted('save')![0][1]).toEqual({ cr: 'cn' })

    q<HTMLButtonElement>('[data-test=col-undo]').click()
    await flushPromises()
    expect(all('[data-test=column-row]')).toHaveLength(4)
    expect(document.querySelector('[data-test=removed-list]')).toBeNull()
    w.unmount()
  })

  it('valida no cliente: nome repetido, nome vazio e estados obrigatórios', async () => {
    const w = mount2()
    const names = all<HTMLInputElement>('[data-test=col-name]')
    names[1].value = 'new'
    names[1].dispatchEvent(new Event('input'))
    await submit()
    expect(q('[data-test=settings-error]').textContent).toContain('Já existe uma coluna chamada')

    names[1].value = ' '
    names[1].dispatchEvent(new Event('input'))
    await submit()
    expect(q('[data-test=settings-error]').textContent).toContain('obrigatório')

    names[1].value = 'Active'
    names[1].dispatchEvent(new Event('input'))
    const cats = all<HTMLSelectElement>('[data-test=col-category]')
    cats[3].value = 'Active'
    cats[3].dispatchEvent(new Event('change'))
    await submit()
    expect(q('[data-test=settings-error]').textContent).toContain('Concluído')
    expect(w.emitted('save')).toBeUndefined()
    w.unmount()
  })

  it('o aviso de cada estado explica o efeito no % concluído', () => {
    const w = mount2()
    expect(q('[data-test=column-row]').textContent).toContain('volta a 0')
    expect(all('[data-test=column-row]')[3].textContent).toContain('vai a 100')
    w.unmount()
  })
})
