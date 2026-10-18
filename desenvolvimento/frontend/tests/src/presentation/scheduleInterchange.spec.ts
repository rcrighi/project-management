import { flushPromises, mount } from '@vue/test-utils'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { ref } from 'vue'
import {
  AddScheduleTask, DeleteScheduleTask, IndentScheduleTask, OutdentScheduleTask, UpdateScheduleTask,
} from '@/application/schedules/ScheduleUseCases'
import { parseImport } from '@/domain/schedules/Interchange'
import type { Schedule, ScheduleTask } from '@/domain/schedules/Schedule'
import type { ScheduleRepository } from '@/domain/schedules/ScheduleRepository'
import ScheduleInterchangePanel from '@/presentation/components/ScheduleInterchangePanel.vue'
import { useScheduleImport } from '@/presentation/composables/useScheduleImport'

const mk = (n: number, over: Partial<ScheduleTask> = {}): ScheduleTask => ({
  id: `t${n}`, rowNumber: n, wbs: String(n), level: 0, name: `Tarefa ${n}`, durationDays: 2,
  start: '2026-10-19', finish: '2026-10-20', percentComplete: 0, resourceNames: '', notes: '',
  isSummary: false, isMilestone: false, status: 'New', columnId: null, predecessors: [], impacts: [],
  baselineStart: null, baselineFinish: null, slackDays: 0, isCritical: false, ...over,
})

/** Repositório em memória que imita a regra de hierarquia da API (recuar exige irmão acima). */
class FakeRepo implements Partial<ScheduleRepository> {
  tasks: ScheduleTask[] = []
  seq = 0
  calls: string[] = []
  failPredecessors = false
  snap = (): Schedule => ({ projectId: 'p', projectName: 'Portal', start: null, finish: null, percentComplete: 0, columns: [], hasBaseline: false, tasks: this.tasks.map((t, i) => ({ ...t, rowNumber: i + 1 })) })
  private blockEnd = (i: number) => { let e = i; while (e + 1 < this.tasks.length && this.tasks[e + 1].level > this.tasks[i].level) e++; return e }
  async addTask(_p: string, t: { afterTaskId?: string | null; durationDays: number; name?: string }) {
    this.calls.push('add')
    const idx = t.afterTaskId ? this.blockEnd(this.tasks.findIndex((x) => x.id === t.afterTaskId)) + 1 : this.tasks.length
    const level = t.afterTaskId ? this.tasks[this.tasks.findIndex((x) => x.id === t.afterTaskId)].level : 0
    this.tasks.splice(idx, 0, mk(++this.seq + 100, { name: t.name ?? 'Nova tarefa', durationDays: t.durationDays, level }))
    return this.snap()
  }
  async updateTask(_p: string, id: string, u: Partial<ScheduleTask> & { predecessors: { taskId: string }[] }) {
    this.calls.push('update')
    if (this.failPredecessors && u.predecessors.length) throw new Error('Dependência circular.')
    this.tasks = this.tasks.map((t) => (t.id === id ? { ...t, ...u, predecessors: u.predecessors.map((d, i) => ({ ...d, rowNumber: i })) } as ScheduleTask : t))
    return this.snap()
  }
  async deleteTask(_p: string, id: string) {
    this.calls.push('delete')
    const i = this.tasks.findIndex((t) => t.id === id)
    this.tasks.splice(i, this.blockEnd(i) - i + 1)
    return this.snap()
  }
  async indent(_p: string, id: string) {
    this.calls.push('indent')
    const i = this.tasks.findIndex((t) => t.id === id)
    if (i === 0 || this.tasks[i].level > this.tasks[i - 1].level) throw new Error('Não é possível recuar esta tarefa')
    this.tasks[i].level++
    return this.snap()
  }
  async outdent() { return this.snap() }
}

const deps = (repo: FakeRepo) => {
  const r = repo as unknown as ScheduleRepository
  return { addScheduleTask: new AddScheduleTask(r), updateScheduleTask: new UpdateScheduleTask(r), deleteScheduleTask: new DeleteScheduleTask(r), indentScheduleTask: new IndentScheduleTask(r), outdentScheduleTask: new OutdentScheduleTask(r) }
}

const csv = 'ID;Nome da tarefa;Nível;Duração (dias);Início;Predecessoras;Recursos;Notas\n1;Fase;1;;;;;\n2;Levantar;2;3;2026-11-02;;Ana;n1\n3;Aprovar;2;0;;2;Carlos;\n4;Entrega;1;2;;3;;\n'
const parsed = () => parseImport('plano.csv', new TextEncoder().encode(csv))

describe('useScheduleImport', () => {
  it('cria as tarefas na ordem, monta a hierarquia e preenche dados e predecessoras', async () => {
    const repo = new FakeRepo()
    const schedule = ref<Schedule | null>(repo.snap())
    const imp = useScheduleImport(deps(repo), 'p', schedule)
    expect(await imp.run((await parsed()).tasks, 'append')).toBe(true)
    const t = schedule.value!.tasks
    expect(t.map((x) => [x.name, x.level])).toEqual([['Fase', 0], ['Levantar', 1], ['Aprovar', 1], ['Entrega', 0]])
    expect(t[1]).toMatchObject({ durationDays: 3, start: '2026-11-02', resourceNames: 'Ana', notes: 'n1' })
    expect(t[2].predecessors.map((d) => d.taskId)).toEqual([t[1].id])
    expect(t[3].predecessors.map((d) => d.taskId)).toEqual([t[2].id])
    expect(imp.finished.value).toBe(true)
    expect(imp.done.value).toBe(imp.total.value)
  })

  it('"substituir" remove antes o que já existia; "adicionar" mantém e vai ao fim', async () => {
    const repo = new FakeRepo()
    repo.tasks = [mk(1, { id: 'old1' }), mk(2, { id: 'old2' })]
    const schedule = ref<Schedule | null>(repo.snap())
    await useScheduleImport(deps(repo), 'p', schedule).run((await parsed()).tasks, 'append')
    expect(schedule.value!.tasks.map((x) => x.name).slice(0, 3)).toEqual(['Tarefa 1', 'Tarefa 2', 'Fase'])

    await useScheduleImport(deps(repo), 'p', schedule).run((await parsed()).tasks, 'replace')
    expect(schedule.value!.tasks.map((x) => x.name)).toEqual(['Fase', 'Levantar', 'Aprovar', 'Entrega'])
  })

  it('predecessora recusada vira aviso e a tarefa é salva sem o vínculo', async () => {
    const repo = new FakeRepo()
    repo.failPredecessors = true
    const schedule = ref<Schedule | null>(repo.snap())
    const imp = useScheduleImport(deps(repo), 'p', schedule)
    expect(await imp.run((await parsed()).tasks, 'append')).toBe(true)
    expect(imp.warnings.value).toHaveLength(2)
    expect(imp.warnings.value[0]).toMatch(/Aprovar.*predecessoras não aplicadas/)
    expect(schedule.value!.tasks[2].predecessors).toEqual([])
  })

  it('cancelar interrompe e informa', async () => {
    const repo = new FakeRepo()
    const schedule = ref<Schedule | null>(repo.snap())
    const imp = useScheduleImport(deps(repo), 'p', schedule)
    const p = imp.run((await parsed()).tasks, 'append')
    imp.cancel()
    expect(await p).toBe(false)
    expect(imp.error.value).toMatch(/cancelada/)
    expect(imp.finished.value).toBe(false)
  })
})

describe('ScheduleInterchangePanel', () => {
  afterEach(() => { vi.restoreAllMocks(); document.body.innerHTML = '' })

  const schedule: Schedule = { projectId: 'p', projectName: 'Portal', start: '2026-10-19', finish: '2026-10-20', percentComplete: 0, columns: [], hasBaseline: false, tasks: [mk(1), mk(2)] }
  const mountPanel = (over: Partial<{ schedule: Schedule }> = {}) => {
    const repo = new FakeRepo()
    const importer = useScheduleImport(deps(repo), 'p', ref(repo.snap()))
    return mount(ScheduleInterchangePanel, { props: { open: true, schedule, importer, ...over }, attachTo: document.body })
  }
  /** O File do jsdom não tem arrayBuffer(), que os navegadores têm. */
  const fileOf = (text: string, name: string) => Object.assign(new File([text], name), { arrayBuffer: async () => new TextEncoder().encode(text).buffer })
  const $ = (sel: string) => document.body.querySelector(sel) as HTMLElement | null

  it('exporta no formato escolhido baixando um arquivo', async () => {
    const create = vi.fn(() => 'blob:x')
    Object.assign(URL, { createObjectURL: create, revokeObjectURL: vi.fn() })
    const click = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => {})
    mountPanel()
    for (const f of ['msproject', 'xlsx', 'csv', 'ics']) $(`[data-test="export-${f}"]`)!.click()
    expect(create).toHaveBeenCalledTimes(4)
    expect(click).toHaveBeenCalledTimes(4)
    await flushPromises()
    expect($('[data-test="export-done"]')?.textContent).toMatch(/iCalendar/)
  })

  it('desabilita a exportação sem tarefas', () => {
    mountPanel({ schedule: { ...schedule, tasks: [] } })
    expect(($('[data-test="export-csv"]') as HTMLButtonElement).disabled).toBe(true)
  })

  it('lê o arquivo, mostra a pré-visualização e pede confirmação para substituir', async () => {
    const w = mountPanel()
    $('[data-test="tab-import"]')!.click()
    await flushPromises()
    const input = $('[data-test="file-input"]') as HTMLInputElement
    Object.defineProperty(input, 'files', { value: [fileOf(csv, 'plano.csv')], configurable: true })
    input.dispatchEvent(new Event('change'))
    await vi.waitFor(() => expect($('[data-test="preview"]')).not.toBeNull())
    expect($('[data-test="kpi-total"]')?.textContent).toBe('4')
    expect($('[data-test="preview"]')!.querySelectorAll('tbody tr')).toHaveLength(4)

    $('[data-test="import-start"]')!.click()
    expect(w.emitted('import')![0][1]).toBe('append')

    ;($('[data-test="mode-replace"]') as HTMLInputElement).click()
    await flushPromises()
    $('[data-test="import-start"]')!.click()
    await flushPromises()
    expect(w.emitted('import')).toHaveLength(1) // ainda pede confirmação
    $('[data-test="replace-confirm"]')!.click()
    expect(w.emitted('import')![1][1]).toBe('replace')
  })

  it('explica o que fazer com .mpp', async () => {
    mountPanel()
    $('[data-test="tab-import"]')!.click()
    await flushPromises()
    const input = $('[data-test="file-input"]') as HTMLInputElement
    Object.defineProperty(input, 'files', { value: [new File(['x'], 'plano.mpp')], configurable: true })
    input.dispatchEvent(new Event('change'))
    await vi.waitFor(() => expect($('[data-test="parse-error"]')).not.toBeNull())
    expect($('[data-test="parse-error"]')!.textContent).toMatch(/XML do Project/)
  })
})
