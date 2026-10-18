import type { Expense, ExpenseInput, ExpensesData } from './Expense'

/** Os custos pertencem a um projeto. */
export interface ExpenseRepository {
  list(projectId: string): Promise<ExpensesData>
  create(projectId: string, input: ExpenseInput): Promise<Expense>
  update(projectId: string, id: string, input: ExpenseInput): Promise<Expense>
  remove(projectId: string, id: string): Promise<void>
}
