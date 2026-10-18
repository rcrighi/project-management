import { validateScmConnection, type ScmConnection, type ScmConnectionInput, type ScmTestResult } from '@/domain/sourceControl/ScmConnection'
import type { ScmConnectionRepository } from '@/domain/sourceControl/ScmConnectionRepository'

export class ListScmConnections {
  constructor(private readonly repository: ScmConnectionRepository) {}
  execute(): Promise<ScmConnection[]> {
    return this.repository.list()
  }
}

/** Cria a conexão quando `editing` é nulo; caso contrário atualiza. */
export class SaveScmConnection {
  constructor(private readonly repository: ScmConnectionRepository) {}
  execute(editing: ScmConnection | null, input: ScmConnectionInput): Promise<ScmConnection> {
    const valid = validateScmConnection(input, editing)
    return editing ? this.repository.update(editing.id, valid) : this.repository.create(valid)
  }
}

export class DeleteScmConnection {
  constructor(private readonly repository: ScmConnectionRepository) {}
  execute(id: string): Promise<void> {
    return this.repository.remove(id)
  }
}

export class TestScmConnection {
  constructor(private readonly repository: ScmConnectionRepository) {}
  execute(id: string): Promise<ScmTestResult> {
    return this.repository.test(id)
  }
}
