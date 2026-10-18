import type { ScmConnection, ScmConnectionInput, ScmTestResult } from './ScmConnection'

export interface ScmConnectionRepository {
  list(): Promise<ScmConnection[]>
  create(input: ScmConnectionInput): Promise<ScmConnection>
  update(id: string, input: ScmConnectionInput): Promise<ScmConnection>
  remove(id: string): Promise<void>
  test(id: string): Promise<ScmTestResult>
}
