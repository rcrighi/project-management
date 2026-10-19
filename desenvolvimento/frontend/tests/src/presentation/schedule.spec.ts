import { flushPromises, mount } from '@vue/test-utils'
import { describe, expect, it, vi } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'
import {
  AddScheduleTask, DeleteScheduleTask, DuplicateScheduleTask, GetSchedule, IndentScheduleTask, MoveScheduleTask, OutdentScheduleTask, SetScheduleTaskColumn, ConfigureBoard, UpdateScheduleTask,
} from '@/application/schedules/ScheduleUseCases'
import type { Schedule, ScheduleTask } from '@/domain/schedules/Schedule'
import type { ScheduleRepository } from '@/domain/schedules/ScheduleRepository'
import GanttChart from '@/presentation/components/GanttChart.vue'
import { buildTimeline } from '@/domain/schedules/GanttLayout'
import { useSchedule } from '@/presentation/composables/useSchedule'

const mk = (n: number, over: Partial<ScheduleTask> = {}): ScheduleTask => ({
  id: `t${n}`, rowNumber: n, wbs: String(n), level: 0, name: `Tarefa ${n}`, durationDays: 2,
  start: '2026-10-19', finish: '2026-10-20', percentComplete: 0, resourceNames: '', notes: '',
  isSummary: false, isMilestone: false, status: 'New', columnId: 'cn', predecessors: [], ...over,
})
const COLUMNS = [
  { id: 'cn', name: 'New', color: '#b2b2b2', category: 'New' as const, wipLimit: null, position: 0 },
  { id: 'ca', name: 'Active', color: '#007acc', category: 'Active' as const, wipLimit: null, position: 1 },
  { id: 'cc', name: 'Closed', color: '#339933', category: 'Closed' as const, wipLimit: null, position: 2 },
]
const sched = (tasks: ScheduleTask[]): Schedule => ({ projectId: 'p', projectName: 'Portal', start: '2026-10-19', finish: '2026-10-20', percentComplete: 0, tasks, columns: COLUMNS })

class FakeRepo implements ScheduleRepository {
  tasks: ScheduleTask[] = [mk(1), mk(2)]
  calls: string[] = []
  lastUpdate?: unknown
  fail?: string
  private snap = () => sched(this.tasks.map((t, i) => ({ ...t, rowNumber: i + 1 })))
  private guard = (name: string) => { this.calls.push(name); if (this.fail) throw new Error(this.fail) }
  async get() { return this.snap() }
  async addTask(_p: string, t: { afterTaskId?: string | null; durationDays: number; name?: string }) {
    this.guard('add')
    const idx = t.afterTaskId ? this.tasks.findIndex((x) => x.id === t.afterTaskId) + 1 : this.tasks.length
    this.tasks.splice(idx, 0, mk(100 + this.tasks.length, { name: t.name ?? 'Nova tarefa', durationDays: t.durationDays, isMilestone: t.durationDays === 0 }))
    return this.snap()
  }
  async updateTask(_p: string, id: string, u: { name: string }) { this.guard('update'); this.lastUpdate = u; this.tasks = this.tasks.map((t) => (t.id === id ? { ...t, ...u } as ScheduleTask : t)); return this.snap() }
  async deleteTask(_p: string, id: string) { this.guard('delete'); this.tasks = this.tasks.filter((t) => t.id !== id); return this.snap() }
  lastShift?: number
  async duplicateTask(_p: string, id: string, shiftDays: number) {
    this.guard('duplicate'); this.lastShift = shiftDays
    const idx = this.tasks.findIndex((x) => x.id === id)
    this.tasks.splice(idx + 1, 0, mk(200 + this.tasks.length, { name: `${this.tasks[idx].name} (cópia)` }))
    return this.snap()
  }
  async indent() { this.guard('indent'); return this.snap() }
  async outdent() { this.guard('outdent'); return this.snap() }
  async move() { this.guard('move'); return this.snap() }
  async setColumn(_p: string, id: string, columnId: string) { this.guard('column'); this.tasks = this.tasks.map((t) => (t.id === id ? { ...t, columnId } : t)); return this.snap() }
  lastBoard?: { columns: unknown; reassign: unknown }
  async configureBoard(_p: string, columns: unknown, reassign: unknown) { this.guard('board'); this.lastBoard = { columns, reassign }; return this.snap() }
}

const deps = (repo = new FakeRepo()) => ({
  repo,
  getSchedule: new GetSchedule(repo),
  addScheduleTask: new AddScheduleTask(repo),
  updateScheduleTask: new UpdateScheduleTask(repo),
  deleteScheduleTask: new DeleteScheduleTask(repo),
  indentScheduleTask: new IndentScheduleTask(repo),
  duplicateScheduleTask: new DuplicateScheduleTask(repo),
  outdentScheduleTask: new OutdentScheduleTask(repo),
  moveScheduleTask: new MoveScheduleTask(repo),
  setScheduleTaskColumn: new SetScheduleTaskColumn(repo),
  configureBoard: new ConfigureBoard(repo),
})

describe('useSchedule', () => {
  it('carrega e adiciona logo após a tarefa selecionada, selecionando a nova', async () => {
    const d = deps()
    const s = useSchedule(d, 'p')
    await s.load()
    expect(s.tasks.value).toHaveLength(2)
    s.selectedId.value = 't1'
    await s.addTask(1)
    expect(s.tasks.value.map((t) => t.name)).toEqual(['Tarefa 1', 'Nova tarefa', 'Tarefa 2'])
    expect(s.selected.value?.name).toBe('Nova tarefa')
  })

  it('duplica a tarefa com deslocamento e seleciona a cópia; recusa deslocamento inválido', async () => {
    const d = deps()
    const s = useSchedule(d, 'p')
    await s.load()
    expect(await s.duplicateTask(s.tasks.value[0], 7)).toBe(true)
    expect(d.repo.lastShift).toBe(7)
    expect(s.tasks.value.map((t) => t.name)).toEqual(['Tarefa 1', 'Tarefa 1 (cópia)', 'Tarefa 2'])
    expect(s.selected.value?.name).toBe('Tarefa 1 (cópia)')
    expect(await s.duplicateTask(s.tasks.value[0], 4000)).toBe(false)
    expect(s.error.value).toContain('entre -3650 e 3650')
    expect(d.repo.calls.filter((c) => c === 'duplicate')).toHaveLength(1)
  })

  it('atualiza mesclando o patch com os valores atuais da tarefa', async () => {
    const d = deps()
    const s = useSchedule(d, 'p')
    await s.load()
    await s.updateTask(s.tasks.value[0], { durationDays: 5 })
    expect(d.repo.lastUpdate).toMatchObject({ name: 'Tarefa 1', durationDays: 5, start: '2026-10-19', predecessors: [] })
  })

  it('valida antes de chamar a API e mantém o erro visível', async () => {
    const d = deps()
    const s = useSchedule(d, 'p')
    await s.load()
    expect(await s.updateTask(s.tasks.value[0], { name: ' ' })).toBe(false)
    expect(s.error.value).toBe('O nome da tarefa é obrigatório.')
    expect(d.repo.calls).toEqual([])
    expect(s.revision.value).toBe(1)
  })

  it('erro da API mantém o cronograma e incrementa a revisão', async () => {
    const d = deps()
    const s = useSchedule(d, 'p')
    await s.load()
    d.repo.fail = 'Dependência circular detectada entre as tarefas.'
    expect(await s.indent(s.tasks.value[1])).toBe(false)
    expect(s.error.value).toContain('circular')
    expect(s.tasks.value).toHaveLength(2)
  })

  it('exclui e limpa a seleção', async () => {
    const s = useSchedule(deps(), 'p')
    await s.load()
    s.selectedId.value = 't2'
    await s.deleteTask(s.tasks.value[1])
    expect(s.tasks.value).toHaveLength(1)
    expect(s.selectedId.value).toBeNull()
  })

  it('recolher um resumo oculta as subtarefas', async () => {
    const d = deps()
    d.repo.tasks = [mk(1, { isSummary: true }), mk(2, { level: 1 }), mk(3)]
    const s = useSchedule(d, 'p')
    await s.load()
    expect(s.visible.value).toHaveLength(3)
    s.toggleCollapse(s.tasks.value[0])
    expect(s.visible.value.map((t) => t.rowNumber)).toEqual([1, 3])
    s.toggleCollapse(s.tasks.value[0])
    expect(s.visible.value).toHaveLength(3)
  })

  it('informa falha ao carregar', async () => {
    const d = deps()
    d.getSchedule = { execute: vi.fn().mockRejectedValue(new Error('Projeto não encontrado.')) } as unknown as GetSchedule
    const s = useSchedule(d, 'x')
    await s.load()
    expect(s.loadError.value).toBe('Projeto não encontrado.')
  })
})

describe('useSchedule — board', () => {
  it('mover o card atualiza a coluna e o estado na hora e chama a API', async () => {
    const d = deps()
    const s = useSchedule(d, 'p')
    await s.load()
    expect(await s.setColumn(s.tasks.value[0], 'ca')).toBe(true)
    expect(d.repo.calls).toContain('column')
    expect(s.tasks.value[0].columnId).toBe('ca')
  })

  it('mover para a coluna em que já está não chama a API', async () => {
    const d = deps()
    const s = useSchedule(d, 'p')
    await s.load()
    await s.setColumn(s.tasks.value[0], 'cn')
    expect(d.repo.calls).toEqual([])
  })

  it('falha ao mover: avisa e recarrega', async () => {
    const d = deps()
    const s = useSchedule(d, 'p')
    await s.load()
    d.repo.fail = 'Coluna não encontrada.'
    expect(await s.setColumn(s.tasks.value[0], 'ca')).toBe(false)
    expect(s.error.value).toBe('Coluna não encontrada.')
  })

  it('configureBoard valida e envia colunas e reassign', async () => {
    const d = deps()
    const s = useSchedule(d, 'p')
    await s.load()
    const columns = COLUMNS.map((c) => ({ id: c.id, name: c.name, color: c.color, category: c.category, wipLimit: null }))
    expect(await s.configureBoard(columns, { x: 'ca' })).toBe(true)
    expect(d.repo.lastBoard).toMatchObject({ reassign: { x: 'ca' } })
    expect(await s.configureBoard(columns.slice(0, 2))).toBe(false) // falta o estado Concluído
    expect(s.error.value).toContain('Concluído')
  })
})

describe('GanttChart', () => {
  const tasks = [
    mk(1, { isSummary: true, start: '2026-10-19', finish: '2026-10-23' }),
    mk(2, { level: 1, start: '2026-10-19', finish: '2026-10-21', percentComplete: 50 }),
    mk(3, { level: 1, start: '2026-10-22', finish: '2026-10-22', durationDays: 0, isMilestone: true, predecessors: [{ taskId: 't2', rowNumber: 2, type: 'FS', lagDays: 0 }] }),
  ]
  it('desenha barras, resumo, marco, vínculo e linha de hoje', () => {
    const w = mount(GanttChart, { props: { tasks, timeline: buildTimeline(tasks, 'day', '2026-10-20'), selectedId: 't2', today: '2026-10-20' } })
    expect(w.find('[data-test=bar-1] .gantt-summary').exists()).toBe(true)
    expect(w.find('[data-test=bar-2] .gantt-bar').exists()).toBe(true)
    expect(w.find('[data-test=bar-2] .gantt-bar-done').exists()).toBe(true)
    expect(w.find('[data-test=bar-3] .gantt-milestone').exists()).toBe(true)
    expect(w.findAll('[data-test=gantt-link]')).toHaveLength(1)
    expect(w.find('[data-test=today-line]').exists()).toBe(true)
    expect(w.find('.gantt-select.is-selected').exists()).toBe(true)
  })
  it('emite seleção ao clicar numa barra', async () => {
    const w = mount(GanttChart, { props: { tasks, timeline: buildTimeline(tasks, 'week', '2026-10-20'), selectedId: null, today: '2026-10-20' } })
    await w.find('[data-test=bar-2]').trigger('click')
    expect(w.emitted('select')?.[0]).toEqual(['t2'])
  })
  it('omite vínculos cuja predecessora está oculta', () => {
    const only = [tasks[2]]
    const w = mount(GanttChart, { props: { tasks: only, timeline: buildTimeline(only, 'day', '2026-10-20'), selectedId: null, today: '2026-10-20' } })
    expect(w.findAll('[data-test=gantt-link]')).toHaveLength(0)
  })
})

describe('GanttChart: baseline e caminho crítico', () => {
  const base = { baselineStart: '2026-10-19', baselineFinish: '2026-10-20' }
  const tasks = [
    mk(1, { ...base, isCritical: true, slackDays: 0, predecessors: [] }),
    mk(2, { ...base, start: '2026-10-21', finish: '2026-10-22', isCritical: true, slackDays: 0, predecessors: [{ taskId: 't1', rowNumber: 1, type: 'FS', lagDays: 0 }] }),
    mk(3, { slackDays: 4, isCritical: false }),
  ]
  const props = (extra: object) => ({ tasks, timeline: buildTimeline(tasks, 'day', '2026-10-20'), selectedId: null, today: '2026-10-20', ...extra })

  it('desenha a barra da baseline só das tarefas que têm baseline e só quando ligada', () => {
    expect(mount(GanttChart, { props: props({ showBaseline: true }) }).findAll('[data-test=baseline-bar]')).toHaveLength(2)
    expect(mount(GanttChart, { props: props({}) }).find('[data-test=baselines]').exists()).toBe(false)
  })
  it('destaca barras e vínculos críticos só quando o caminho crítico está ligado', () => {
    const on = mount(GanttChart, { props: props({ showCritical: true }) })
    expect(on.find('[data-test=bar-1] .gantt-bar').classes()).toContain('is-critical')
    expect(on.find('[data-test=bar-3] .gantt-bar').classes()).not.toContain('is-critical')
    expect(on.find('[data-test=gantt-link]').classes()).toContain('is-critical')
    const off = mount(GanttChart, { props: props({}) })
    expect(off.find('[data-test=bar-1] .gantt-bar').classes()).not.toContain('is-critical')
    expect(off.find('[data-test=gantt-link]').classes()).not.toContain('is-critical')
  })
  it('mostra folga e variação da baseline na dica da barra', () => {
    const w = mount(GanttChart, { props: props({ showBaseline: true, showCritical: true }) })
    expect(w.find('[data-test=bar-2] title').text()).toContain('Baseline: 19/10/2026 – 20/10/2026')
    expect(w.find('[data-test=bar-2] title').text()).toContain('+2 d')
    expect(w.find('[data-test=bar-3] title').text()).toContain('Folga: 4 dias úteis')
  })
})

describe('ScheduleView', () => {
  const json = (b: unknown, status = 200) => new Response(JSON.stringify(b), { status, headers: { 'Content-Type': 'application/json' } })

  async function open(scheduleBody: Schedule | null, status = 200) {
    const fetchMock = vi.fn().mockImplementation(async (url: string, init?: RequestInit) => {
      if (url.includes('/public')) return json({ appName: 'Project Management', loginType: 'Single', backgroundImageUrl: null, ssoProviders: [] })
      if (url.endsWith('/checklist')) return json([])
      if (init?.method === 'PUT') return json(scheduleBody)
      return status === 200 ? json(scheduleBody) : json({ detail: 'Projeto não encontrado.' }, status)
    })
    vi.stubGlobal('fetch', fetchMock)
    const { default: ScheduleView } = await import('@/presentation/views/ScheduleView.vue')
    const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/projetos/:id/cronograma', component: ScheduleView }, { path: '/projetos', component: { template: '<i/>' } }] })
    await router.push('/projetos/p/cronograma')
    const w = mount(ScheduleView, { global: { plugins: [router], stubs: { RouterLink: true } } })
    await flushPromises()
    return { w, fetchMock, router }
  }

  it('mostra tabela, Gantt, resumo do projeto e colunas editáveis', async () => {
    const tasks = [mk(1, { isSummary: true, durationDays: 3 }), mk(2, { level: 1, predecessors: [{ taskId: 't9', rowNumber: 9, type: 'SS', lagDays: 1 }] })]
    const { w } = await open({ ...sched(tasks), percentComplete: 25 })

    expect(w.find('[data-test=project-name]').text()).toBe('Portal')
    expect(w.findAll('[data-test=task-row]')).toHaveLength(2)
    expect(w.find('[data-test=gantt]').exists()).toBe(true)
    expect(w.text()).toContain('2 tarefas')
    expect(w.text()).toContain('Concluído: 25%')
    const rows = w.findAll('[data-test=task-row]')
    expect((rows[0].find('[data-test=cell-duration]').element as HTMLInputElement).disabled).toBe(true)  // resumo
    expect((rows[1].find('[data-test=cell-pred]').element as HTMLInputElement).value).toBe('9SS+1d')
    expect(rows[1].find('[data-test=cell-finish]').text()).toBe('20/10/2026')
    vi.unstubAllGlobals()
  })

  it('edita o nome e envia a atualização à API', async () => {
    const { w, fetchMock } = await open(sched([mk(1)]))
    const input = w.find('[data-test=cell-name]')
    await input.setValue('Renomeada')
    await input.trigger('change')
    await flushPromises()
    const put = fetchMock.mock.calls.find((c) => c[1]?.method === 'PUT')!
    expect(put[0]).toBe('/api/projects/p/schedule/tasks/t1')
    expect(JSON.parse(put[1].body)).toMatchObject({ name: 'Renomeada', durationDays: 2, start: '2026-10-19' })
    vi.unstubAllGlobals()
  })

  it('duração inválida mostra erro e não chama a API', async () => {
    const { w, fetchMock } = await open(sched([mk(1)]))
    const input = w.find('[data-test=cell-duration]')
    await input.setValue('abc')
    await input.trigger('change')
    await flushPromises()
    expect(w.find('[data-test=error]').text()).toContain('Duração inválida')
    expect(fetchMock.mock.calls.some((c) => c[1]?.method === 'PUT')).toBe(false)
    vi.unstubAllGlobals()
  })

  it('predecessora para tarefa inexistente é recusada no cliente', async () => {
    const { w } = await open(sched([mk(1)]))
    const input = w.find('[data-test=cell-pred]')
    await input.setValue('7')
    await input.trigger('change')
    await flushPromises()
    expect(w.find('[data-test=error]').text()).toBe('A tarefa 7 não existe.')
    vi.unstubAllGlobals()
  })

  it('botões dependem de seleção; selecionar habilita recuar/excluir e a exclusão pede confirmação', async () => {
    const { w, fetchMock } = await open(sched([mk(1), mk(2)]))
    expect((w.find('[data-test=indent]').element as HTMLButtonElement).disabled).toBe(true)
    await w.findAll('[data-test=task-row]')[1].trigger('click')
    expect((w.find('[data-test=indent]').element as HTMLButtonElement).disabled).toBe(false)

    await w.find('[data-test=delete-task]').trigger('click')
    expect(document.body.textContent).toContain('Excluir a tarefa "Tarefa 2"?')
    document.querySelector<HTMLButtonElement>('[data-test=confirm-ok]')!.click()
    await flushPromises()
    expect(fetchMock.mock.calls.some((c) => c[1]?.method === 'DELETE' && String(c[0]).endsWith('/tasks/t2'))).toBe(true)
    vi.unstubAllGlobals()
  })

  it('troca a escala de tempo e volta para a lista de projetos', async () => {
    const { w, router } = await open(sched([mk(1)]))
    await w.find('[data-test=zoom-month]').trigger('click')
    expect(w.find('[data-test=zoom-month]').classes()).toContain('is-active')
    await w.find('[data-test=back]').trigger('click')
    await flushPromises()
    expect(router.currentRoute.value.path).toBe('/projetos')
    vi.unstubAllGlobals()
  })

  it('cronograma vazio oferece criar a primeira tarefa', async () => {
    const { w } = await open(sched([]))
    expect(w.find('[data-test=empty]').exists()).toBe(true)
    expect(w.find('[data-test=empty-add]').exists()).toBe(true)
    vi.unstubAllGlobals()
  })

  it('mostra erro quando o projeto não existe', async () => {
    const { w } = await open(null, 404)
    expect(w.find('[data-test=load-error]').text()).toBe('Projeto não encontrado.')
    vi.unstubAllGlobals()
  })

  describe('duplo clique abre o cadastro da tarefa', () => {
    const dialog = () => document.querySelector<HTMLElement>('[data-test=task-dialog]')
    const field = <T extends HTMLElement>(sel: string) => document.querySelector<T>(sel)!

    it('na linha da lista: abre com os dados da tarefa e salva pela API', async () => {
      const { w, fetchMock } = await open(sched([mk(1, { name: 'Modelar banco', resourceNames: 'Ana', notes: 'tabelas' }), mk(2)]))
      await w.findAll('[data-test=task-row]')[0].trigger('click')
      expect(dialog()).toBeNull() // clique simples não abre

      await w.findAll('[data-test=task-row]')[0].trigger('dblclick')
      expect(dialog()).not.toBeNull()
      expect(field<HTMLInputElement>('[data-test=dialog-name]').value).toBe('Modelar banco')
      expect(field<HTMLButtonElement>('[data-test=dialog-resources] button').textContent?.trim()).toBe('Ana')
      expect(field<HTMLTextAreaElement>('[data-test=dialog-notes]').value).toBe('tabelas')

      field<HTMLInputElement>('[data-test=dialog-name]').value = 'Modelar banco v2'
      field<HTMLInputElement>('[data-test=dialog-name]').dispatchEvent(new Event('input'))
      field<HTMLButtonElement>('[data-test=dialog-save]').click()
      await flushPromises()
      const put = fetchMock.mock.calls.find((c) => c[1]?.method === 'PUT')!
      expect(put[0]).toBe('/api/projects/p/schedule/tasks/t1')
      expect(JSON.parse(put[1].body)).toMatchObject({ name: 'Modelar banco v2', resourceNames: 'Ana', notes: 'tabelas' })
      expect(dialog()).toBeNull() // fecha ao salvar
      w.unmount()
      vi.unstubAllGlobals()
    })

    it('na barra do Gantt abre a tarefa correspondente', async () => {
      const { w } = await open(sched([mk(1), mk(2, { name: 'Prototipar telas' })]))
      await w.find('[data-test=bar-2]').trigger('dblclick')
      expect(dialog()).not.toBeNull()
      expect(field<HTMLInputElement>('[data-test=dialog-name]').value).toBe('Prototipar telas')
      field<HTMLButtonElement>('[data-test=dialog-close]').click()
      await flushPromises()
      expect(dialog()).toBeNull()
      w.unmount()
      vi.unstubAllGlobals()
    })

    it('duplo clique no botão de expandir/recolher não abre o cadastro', async () => {
      const { w } = await open(sched([mk(1, { isSummary: true, level: 0 }), mk(2, { level: 1 })]))
      await w.find('[data-test=twisty]').trigger('dblclick')
      expect(dialog()).toBeNull()
      w.unmount()
      vi.unstubAllGlobals()
    })

    it('fases (tarefas-resumo) abrem com datas, duração e % bloqueados', async () => {
      const { w } = await open(sched([mk(1, { isSummary: true, level: 0, name: 'Fase 1' }), mk(2, { level: 1 })]))
      await w.findAll('[data-test=task-row]')[0].trigger('dblclick')
      expect(field<HTMLInputElement>('[data-test=dialog-name]').value).toBe('Fase 1')
      expect(field<HTMLInputElement>('[data-test=dialog-duration]').disabled).toBe(true)
      expect(field<HTMLInputElement>('[data-test=dialog-start]').disabled).toBe(true)
      expect(field<HTMLInputElement>('[data-test=dialog-percent]').disabled).toBe(true)
      expect(field<HTMLButtonElement>('[data-test=dialog-resources] button').disabled).toBe(false)
      w.unmount()
      vi.unstubAllGlobals()
    })
  })
  describe('baseline e caminho crítico', () => {
    const withBase = { baselineStart: '2026-10-19', baselineFinish: '2026-10-19' }
    const crit = (hasBaseline: boolean) => ({
      ...sched([mk(1, { isCritical: true, ...(hasBaseline ? withBase : {}) }), mk(2, { slackDays: 3, isCritical: false })]),
      hasBaseline,
    })

    it('sem baseline: salvar chama a API direto e limpar/baseline ficam desabilitados', async () => {
      const { w, fetchMock } = await open(crit(false))
      expect((w.find('[data-test=clear-baseline]').element as HTMLButtonElement).disabled).toBe(true)
      expect((w.find('[data-test=toggle-baseline]').element as HTMLButtonElement).disabled).toBe(true)
      await w.find('[data-test=save-baseline]').trigger('click')
      await flushPromises()
      expect(w.find('[data-test=confirm-dialog]').exists()).toBe(false)
      expect(fetchMock.mock.calls.some((c) => c[0] === '/api/projects/p/schedule/baseline' && c[1]?.method === 'POST')).toBe(true)
      vi.unstubAllGlobals()
    })

    it('com baseline: pede confirmação antes de substituir e mostra a variação do término', async () => {
      const { w, fetchMock } = await open({ ...crit(true), finish: '2026-10-21' })
      expect(w.find('[data-test=baseline-variance]').text()).toContain('+2 d')
      await w.find('[data-test=save-baseline]').trigger('click')
      expect(document.body.querySelector('[data-test=confirm-dialog]')).not.toBeNull()
      expect(fetchMock.mock.calls.some((c) => c[1]?.method === 'POST')).toBe(false)
      ;(document.body.querySelector('[data-test=confirm-ok]') as HTMLButtonElement).click()
      await flushPromises()
      expect(fetchMock.mock.calls.some((c) => c[0] === '/api/projects/p/schedule/baseline' && c[1]?.method === 'POST')).toBe(true)
      await w.find('[data-test=clear-baseline]').trigger('click')
      await flushPromises()
      expect(fetchMock.mock.calls.some((c) => c[0] === '/api/projects/p/schedule/baseline' && c[1]?.method === 'DELETE')).toBe(true)
      vi.unstubAllGlobals()
    })

    it('o botão abre a tela do caminho crítico, que liga o destaque no Gantt', async () => {
      const { w } = await open(crit(false))
      expect(document.body.querySelector('[data-test=critical-dialog]')).toBeNull()
      await w.find('[data-test=toggle-critical]').trigger('click')
      expect(document.body.querySelector('[data-test=critical-dialog]')).not.toBeNull()
      expect(w.find('[data-test=critical-count]').exists()).toBe(false)
      ;(document.body.querySelector('[data-test=highlight-gantt]') as HTMLButtonElement).click()
      await flushPromises()
      expect(w.find('[data-test=critical-count]').text()).toContain('1')
      expect(w.find('[data-test=bar-1] .gantt-bar').classes()).toContain('is-critical')
      ;(document.body.querySelector('[data-test=critical-close]') as HTMLButtonElement).click()
      await flushPromises()
      expect(document.body.querySelector('[data-test=critical-dialog]')).toBeNull()
      vi.unstubAllGlobals()
    })
  })
})
