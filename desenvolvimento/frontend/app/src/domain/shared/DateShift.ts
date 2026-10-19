import { DomainError } from './DomainError'
import { L, LF } from './Localization'

/** Deslocamento máximo (em dias corridos) ao duplicar; o mesmo limite vale na API. */
export const MAX_SHIFT_DAYS = 3650

/** Dias corridos somados às datas da cópia (negativo = antecipa; 0 = mantém). */
export function validateShiftDays(value: number): number {
  if (!Number.isInteger(value)) throw new DomainError(L('Informe o deslocamento em dias inteiros.'))
  if (Math.abs(value) > MAX_SHIFT_DAYS) throw new DomainError(LF('O deslocamento deve estar entre -{MAX_SHIFT_DAYS} e {MAX_SHIFT_DAYS2} dias.', { MAX_SHIFT_DAYS, MAX_SHIFT_DAYS2: MAX_SHIFT_DAYS }))
  return value
}
