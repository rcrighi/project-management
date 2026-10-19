import { ref } from 'vue'
import type { ImpactInput, ImpactReason } from '@/domain/impacts/Impact'
import type { Schedule } from '@/domain/schedules/Schedule'
import type { Container } from '@/infrastructure/di/container'
import { translateLiteral as tl } from '../i18n'

type ImpactDeps = Pick<Container, 'addTaskImpact' | 'updateTaskImpact' | 'deleteTaskImpact' | 'listImpactReasons' | 'addImpactReason' | 'updateImpactReason' | 'deleteImpactReason'>

/**
 * Registrar, editar, resolver e excluir impactos. Cada operação devolve o cronograma atualizado,
 * entregue a `onSchedule` para a tela refletir a mudança.
 */
export function useImpactActions(deps: ImpactDeps, projectId: string, onSchedule: (schedule: Schedule) => void | Promise<void>) {
  const saving = ref(false)
  const error = ref('')

  async function run(action: () => Promise<Schedule>, fallback: string): Promise<boolean> {
    saving.value = true
    error.value = ''
    try {
      await onSchedule(await action())
      return true
    } catch (e) {
      error.value = e instanceof Error ? e.message : fallback
      return false
    } finally {
      saving.value = false
    }
  }

  const reasons = ref<ImpactReason[]>([])

  async function runReasons(action: () => Promise<ImpactReason[]>, fallback: string): Promise<boolean> {
    error.value = ''
    try {
      reasons.value = await action()
      return true
    } catch (e) {
      error.value = e instanceof Error ? e.message : fallback
      return false
    }
  }

  return {
    saving,
    reasons,
    loadReasons: () => runReasons(() => deps.listImpactReasons.execute(projectId), tl('Não foi possível carregar os motivos.')),
    addReason: (name: string) => runReasons(() => deps.addImpactReason.execute(projectId, name), tl('Não foi possível adicionar o motivo.')),
    updateReason: (id: string, name: string) => runReasons(() => deps.updateImpactReason.execute(projectId, id, name), tl('Não foi possível renomear o motivo.')),
    removeReason: (id: string) => runReasons(() => deps.deleteImpactReason.execute(projectId, id), tl('Não foi possível remover o motivo.')),
    error,
    add: (taskId: string, input: ImpactInput) => run(() => deps.addTaskImpact.execute(projectId, taskId, input), tl('Não foi possível registrar o impacto.')),
    update: (impactId: string, input: ImpactInput, resolved: boolean) =>
      run(() => deps.updateTaskImpact.execute(projectId, impactId, input, resolved), tl('Não foi possível atualizar o impacto.')),
    remove: (impactId: string) => run(() => deps.deleteTaskImpact.execute(projectId, impactId), tl('Não foi possível excluir o impacto.')),
  }
}
