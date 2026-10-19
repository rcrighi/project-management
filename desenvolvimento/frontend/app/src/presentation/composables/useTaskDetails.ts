import { computed, ref, watch } from 'vue'
import { parseDuration, parsePredecessors, validatePercent } from '@/domain/schedules/ScheduleRules'
import type { Container } from '@/infrastructure/di/container'
import type { TaskForm } from '../components/TaskDialog.vue'
import { useTaskChecklist } from './useTaskChecklist'
import { useTaskAttachments } from './useTaskAttachments'
import { useImpactActions } from './useImpactActions'
import type { useSchedule } from './useSchedule'
import { useTaskComments } from './useTaskComments'
import { useTaskHistory } from './useTaskHistory'
import { translateLiteral as tl } from '../i18n'

type Deps = Pick<Container, 'listTaskChecklist' | 'addChecklistItem' | 'updateChecklistItem' | 'deleteChecklistItem' | 'listTaskAttachments' | 'addTaskAttachment' | 'updateTaskAttachment' | 'deleteTaskAttachment' | 'downloadTaskAttachment' | 'listTaskComments' | 'addTaskComment' | 'updateTaskComment' | 'deleteTaskComment' | 'listMentionableUsers' | 'getTaskHistory' | 'addTaskImpact' | 'updateTaskImpact' | 'deleteTaskImpact' | 'listImpactReasons' | 'addImpactReason' | 'updateImpactReason' | 'deleteImpactReason'>

/**
 * Tela de detalhes (cadastro) de uma tarefa, igual no Board e no Cronograma: editar campos, trocar o estado,
 * excluir, e ainda o diário, os impactos e o histórico de alterações da tarefa.
 */
export function useTaskDetails(deps: Deps, projectId: string, s: ReturnType<typeof useSchedule>, parentNameOf: (taskId: string) => string | null) {
  const id = ref<string | null>(null)
  const error = ref('')
  const confirmDelete = ref(false)
  const task = computed(() => s.tasks.value.find((t) => t.id === id.value) ?? null)
  /** Tudo o que está dentro da fase (tarefas e subfases), na ordem do cronograma. */
  const phaseTasks = computed(() => {
    const list = s.tasks.value
    const idx = list.findIndex((t) => t.id === id.value)
    if (idx < 0 || !list[idx].isSummary) return []
    const out = []
    for (let i = idx + 1; i < list.length && list[i].level > list[idx].level; i++) out.push(list[i])
    return out
  })
  const parent = computed(() => (id.value ? parentNameOf(id.value) : null))

  const comments = useTaskComments(deps, projectId)
  const attachments = useTaskAttachments(deps, projectId)
  const checklist = useTaskChecklist(deps, projectId)
  const history = useTaskHistory(deps, projectId)
  const impacts = useImpactActions(deps, projectId, (schedule) => { s.schedule.value = schedule })
  watch(id, (value) => { void comments.load(value); void attachments.load(value); void checklist.load(value); if (value) void impacts.loadReasons() })

  const open = (taskId: string) => { error.value = ''; id.value = taskId }
  const close = () => { id.value = null; error.value = '' }

  async function save(form: TaskForm) {
    const current = task.value
    if (!current) return
    error.value = ''
    try {
      const ok = await s.updateTask(current, {
        name: form.name,
        durationDays: parseDuration(form.duration),
        start: form.start,
        percentComplete: validatePercent(Number(form.percent)),
        resourceNames: form.resources.trim(),
        notes: form.notes.trim(),
        predecessors: parsePredecessors(form.predecessors, s.tasks.value, current.id),
      })
      if (ok) close()
      else error.value = s.error.value
    } catch (e) {
      error.value = e instanceof Error ? e.message : tl('Valor inválido.')
    }
  }

  async function changeColumn(columnId: string) {
    if (task.value && !(await s.setColumn(task.value, columnId))) error.value = s.error.value
  }

  async function remove() {
    confirmDelete.value = false
    if (task.value && (await s.deleteTask(task.value))) close()
  }

  return { id, task, phaseTasks, parent, error, confirmDelete, comments, attachments, checklist, history, impacts, open, close, save, changeColumn, remove }
}

export type TaskDetails = ReturnType<typeof useTaskDetails>
