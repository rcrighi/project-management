import type { AiAccount, AiAccountInput, AiCliStatus, AiLoginStatus, AiModels, AiProvider, AiTestResult } from './AiAccount'

export interface AiAccountRepository {
  list(): Promise<AiAccount[]>
  create(input: AiAccountInput): Promise<AiAccount>
  update(id: string, input: AiAccountInput): Promise<AiAccount>
  remove(id: string): Promise<void>
  test(id: string): Promise<AiTestResult>
  models(id: string): Promise<AiModels>
  cliStatus(): Promise<AiCliStatus[]>
  startLogin(provider: AiProvider): Promise<AiLoginStatus>
  getLogin(id: string): Promise<AiLoginStatus>
  submitLoginCode(id: string, code: string): Promise<AiLoginStatus>
  cancelLogin(id: string): Promise<void>
  logout(provider: AiProvider): Promise<void>
}
