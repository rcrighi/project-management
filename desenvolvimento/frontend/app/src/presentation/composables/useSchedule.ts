import { computed, ref } from 'vue'
import type { ColumnDraft } from '@/domain/boards/BoardRules'
import type { MoveDirection, Schedule, ScheduleTask, TaskUpdate } from '@/domain/schedules/Schedule'
import { visibleTasks } from '@/domain/schedules/ScheduleRules'
import type { Container } from '@/infrastructure/di/container'
import { translateLiteral as tl } from '../i18n'

type ScheduleDeps = Pick<
  Container,
  'getSchedule' | 'addScheduleTask' | 'updateScheduleTask' | 'deleteScheduleTask' | 'indentScheduleTask' | 'outdentScheduleTask' | 'moveScheduleTask' | 'duplicateScheduleTask' | 'setScheduleTaskColumn' | 'configureBoard' | 'saveScheduleBaseline' | 'clearScheduleBaseline'
>

export function useSchedule(deps: ScheduleDeps, projectId: string) {
  const schedule = ref<Schedule | null>(null)
  const loading = ref(true)
  const loadError = ref('')
  const error = ref('')
  const saving = ref(false)
  const selectedId = ref<string | null>(null)
  const collapsed = ref(new Set<string>())
  /** Muda quando uma edição é recusada, para as células voltarem ao valor salvo. */
  const revision = ref(0)

  const tasks = computed(() => schedule.value?.tasks ?? [])
  const visible = computed(() => visibleTasks(tasks.value, collapsed.value))
  const selected = computed(() => tasks.value.find((t) => t.id === selectedId.value) ?? null)

  async function load() {
    loading.value = true
    loadError.value = ''
    try {
      schedule.value = await deps.getSchedule.execute(projectId)
    } catch (e) {
      loadError.value = e instanceof Error ? e.message : tl('Não foi possível carregar o cronograma.')
    } finally {
      loading.value = false
    }
  }

  /** Registra um erro de entrada (antes de chamar a API) e faz as células voltarem ao valor salvo. */
  function reject(e: unknown) {
    error.value = e instanceof Error ? e.message : tl('Valor inválido.')
    revision.value++
  }

  /** Faz as células voltarem ao valor salvo, sem mostrar erro (ex.: texto normalizado). */
  const resync = () => { revision.value++ }

  /** Aplica uma operação que devolve o cronograma recalculado; em erro mantém o estado e avisa. */
  async function apply(action: () => Promise<Schedule>, fallback: string): Promise<boolean> {
    saving.value = true
    error.value = ''
    try {
      schedule.value = await action()
      return true
    } catch (e) {
      error.value = e instanceof Error ? e.message : fallback
      revision.value++
      return false
    } finally {
      saving.value = false
    }
  }

  /** Insere após `afterTaskId` (ou, se omitido, após a tarefa selecionada). */
  async function addTask(durationDays = 1, name?: string, afterTaskId: string | null = selectedId.value) {
    const before = new Set(tasks.value.map((t) => t.id))
    const ok = await apply(() => deps.addScheduleTask.execute(projectId, { name, afterTaskId, durationDays }), tl('Não foi possível adicionar a tarefa.'))
    if (ok) selectedId.value = tasks.value.find((t) => !before.has(t.id))?.id ?? selectedId.value
    return ok
  }

  const updateTask = (task: ScheduleTask, patch: Partial<TaskUpdate>) =>
    apply(() => deps.updateScheduleTask.execute(projectId, task.id, {
      name: task.name,
      durationDays: task.durationDays,
      start: task.start,
      percentComplete: task.percentComplete,
      resourceNames: task.resourceNames,
      notes: task.notes,
      predecessors: task.predecessors.map((d) => ({ taskId: d.taskId, type: d.type, lagDays: d.lagDays })),
      ...patch,
    }), tl('Não foi possível salvar a tarefa.'))

  const deleteTask = async (task: ScheduleTask) => {
    const ok = await apply(() => deps.deleteScheduleTask.execute(projectId, task.id), tl('Não foi possível excluir a tarefa.'))
    if (ok && !tasks.value.some((t) => t.id === selectedId.value)) selectedId.value = null
    return ok
  }
  /** Move o card de coluna: atualiza na hora e confirma na API (se falhar, recarrega o cronograma). */
  async function setColumn(task: ScheduleTask, columnId: string): Promise<boolean> {
    if (task.columnId === columnId) return true
    const column = schedule.value?.columns.find((c) => c.id === columnId)
    const previous = schedule.value
    task.columnId = columnId
    if (column) task.status = column.category
    saving.value = true
    error.value = ''
    try {
      schedule.value = await deps.setScheduleTaskColumn.execute(projectId, task.id, columnId)
      return true
    } catch (e) {
      schedule.value = previous
      error.value = e instanceof Error ? e.message : tl('Não foi possível mover o card.')
      await load()
      return false
    } finally {
      saving.value = false
    }
  }

  /** Salva as colunas do board; `reassign` diz para onde vão os cards das colunas removidas. */
  const configureBoard = (columns: ColumnDraft[], reassign: Record<string, string> = {}) =>
    apply(() => deps.configureBoard.execute(projectId, columns, reassign), tl('Não foi possível salvar a configuração do board.'))

  const saveBaseline = () => apply(() => deps.saveScheduleBaseline.execute(projectId), tl('Não foi possível salvar a baseline.'))
  const clearBaseline = () => apply(() => deps.clearScheduleBaseline.execute(projectId), tl('Não foi possível limpar a baseline.'))

  const indent = (task: ScheduleTask) => apply(() => deps.indentScheduleTask.execute(projectId, task.id), tl('Não foi possível recuar a tarefa.'))
  const outdent = (task: ScheduleTask) => apply(() => deps.outdentScheduleTask.execute(projectId, task.id), tl('Não foi possível avançar a tarefa.'))
  const move = (task: ScheduleTask, direction: MoveDirection) => apply(() => deps.moveScheduleTask.execute(projectId, task.id, direction), tl('Não foi possível mover a tarefa.'))

  /** Duplica a tarefa (com subtarefas) e seleciona a cópia. */
  async function duplicateTask(task: ScheduleTask, shiftDays: number) {
    const before = new Set(tasks.value.map((t) => t.id))
    const ok = await apply(() => deps.duplicateScheduleTask.execute(projectId, task.id, shiftDays), tl('Não foi possível duplicar a tarefa.'))
    if (ok) selectedId.value = tasks.value.find((t) => !before.has(t.id))?.id ?? selectedId.value
    return ok
  }

  function toggleCollapse(task: ScheduleTask) {
    const next = new Set(collapsed.value)
    if (!next.delete(task.id)) next.add(task.id)
    collapsed.value = next
  }

  return {
    schedule, tasks, visible, selected, selectedId, collapsed, loading, loadError, error, saving, revision,
    reject, resync, load, addTask, setColumn, configureBoard, saveBaseline, clearBaseline, updateTask, deleteTask, indent, outdent, move, duplicateTask, toggleCollapse,
  }
}
