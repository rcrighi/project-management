import type { Expense, ExpenseInput, ExpensesData } from '@/domain/expenses/Expense'
import type { ExpenseRepository } from '@/domain/expenses/ExpenseRepository'
import type { HttpClient } from '../http/HttpClient'

export class HttpExpenseRepository implements ExpenseRepository {
  constructor(private readonly http: HttpClient) {}

  private base = (projectId: string) => `/api/projects/${projectId}/expenses`

  list(projectId: string): Promise<ExpensesData> {
    return this.http.request('GET', this.base(projectId))
  }

  create(projectId: string, input: ExpenseInput): Promise<Expense> {
    return this.http.request('POST', this.base(projectId), input)
  }

  update(projectId: string, id: string, input: ExpenseInput): Promise<Expense> {
    return this.http.request('PUT', `${this.base(projectId)}/${id}`, input)
  }

  async remove(projectId: string, id: string): Promise<void> {
    await this.http.request('DELETE', `${this.base(projectId)}/${id}`)
  }
}
