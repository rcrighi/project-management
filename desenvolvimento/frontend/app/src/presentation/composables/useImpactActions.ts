import { ref } from 'vue'
import type { ImpactInput } from '@/domain/impacts/Impact'
import type { Schedule } from '@/domain/schedules/Schedule'
import type { Container } from '@/infrastructure/di/container'

type ImpactDeps = Pick<Container, 'addTaskImpact' | 'updateTaskImpact' | 'deleteTaskImpact'>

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

  return {
    saving,
    error,
    add: (taskId: string, input: ImpactInput) => run(() => deps.addTaskImpact.execute(projectId, taskId, input), 'Não foi possível registrar o impacto.'),
    update: (impactId: string, input: ImpactInput, resolved: boolean) =>
      run(() => deps.updateTaskImpact.execute(projectId, impactId, input, resolved), 'Não foi possível atualizar o impacto.'),
    remove: (impactId: string) => run(() => deps.deleteTaskImpact.execute(projectId, impactId), 'Não foi possível excluir o impacto.'),
  }
}
