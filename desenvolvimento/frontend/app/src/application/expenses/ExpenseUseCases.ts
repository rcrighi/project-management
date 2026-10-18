import { EMPTY_EXPENSES, validateExpense, type Expense, type ExpenseInput, type ExpensesData } from '@/domain/expenses/Expense'
import type { ExpenseRepository } from '@/domain/expenses/ExpenseRepository'

export class ListExpenses {
  constructor(private readonly repository: ExpenseRepository) {}
  async execute(projectId: string): Promise<ExpensesData> {
    const data = await this.repository.list(projectId)
    return { items: data?.items ?? EMPTY_EXPENSES.items, summary: { ...EMPTY_EXPENSES.summary, ...data?.summary } }
  }
}

export class SaveExpense {
  constructor(private readonly repository: ExpenseRepository) {}
  /** Cria quando `id` é nulo; caso contrário atualiza. */
  execute(projectId: string, id: string | null, input: ExpenseInput): Promise<Expense> {
    const valid = validateExpense(input)
    return id ? this.repository.update(projectId, id, valid) : this.repository.create(projectId, valid)
  }
}

export class DeleteExpense {
  constructor(private readonly repository: ExpenseRepository) {}
  execute(projectId: string, id: string): Promise<void> {
    return this.repository.remove(projectId, id)
  }
}
