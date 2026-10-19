import { DomainError } from '@/domain/shared/DomainError'
import { validateAiAccount, type AiAccount, type AiAccountInput, type AiCliStatus, type AiLoginStatus, type AiModels, type AiProvider, type AiTestResult } from '@/domain/ai/AiAccount'
import type { AiAccountRepository } from '@/domain/ai/AiAccountRepository'
import { L } from '../../domain/shared/Localization'

export class ListAiAccounts {
  constructor(private readonly repository: AiAccountRepository) {}
  execute(): Promise<AiAccount[]> {
    return this.repository.list()
  }
}

/** Cria a conta quando `editing` é nulo; caso contrário atualiza. */
export class SaveAiAccount {
  constructor(private readonly repository: AiAccountRepository) {}
  execute(editing: AiAccount | null, input: AiAccountInput): Promise<AiAccount> {
    const valid = validateAiAccount(input, editing)
    return editing ? this.repository.update(editing.id, valid) : this.repository.create(valid)
  }
}

export class DeleteAiAccount {
  constructor(private readonly repository: AiAccountRepository) {}
  execute(id: string): Promise<void> {
    return this.repository.remove(id)
  }
}

export class TestAiAccount {
  constructor(private readonly repository: AiAccountRepository) {}
  execute(id: string): Promise<AiTestResult> {
    return this.repository.test(id)
  }
}

export class GetAiCliStatus {
  constructor(private readonly repository: AiAccountRepository) {}
  execute(): Promise<AiCliStatus[]> {
    return this.repository.cliStatus()
  }
}

/** Login de assinatura conduzido pela interface (navegador → código). */
export class AiCliLogin {
  constructor(private readonly repository: AiAccountRepository) {}
  start(provider: AiProvider): Promise<AiLoginStatus> {
    return this.repository.startLogin(provider)
  }
  get(id: string): Promise<AiLoginStatus> {
    return this.repository.getLogin(id)
  }
  submitCode(id: string, code: string): Promise<AiLoginStatus> {
    const clean = code.trim()
    if (!clean) throw new DomainError(L('Cole o código exibido após autorizar o acesso.'))
    return this.repository.submitLoginCode(id, clean)
  }
  cancel(id: string): Promise<void> {
    return this.repository.cancelLogin(id)
  }
  logout(provider: AiProvider): Promise<void> {
    return this.repository.logout(provider)
  }
}

export class ListAiModels {
  constructor(private readonly repository: AiAccountRepository) {}
  execute(accountId: string): Promise<AiModels> {
    return this.repository.models(accountId)
  }
}
