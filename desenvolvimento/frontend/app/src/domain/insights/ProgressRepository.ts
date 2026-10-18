import type { ProgressPoint } from './ProgressPoint'

export interface ProgressRepository {
  history(projectId: string): Promise<ProgressPoint[]>
}
