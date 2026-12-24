import { expect, test } from 'vitest'
import { daysUntil, formatMinutes, parseDate, toDateValue } from './format'

test('counts calendar days whatever the time of day', () => {
  expect(daysUntil('2026-06-16', new Date(2026, 5, 15, 23, 59))).toBe(1)
  expect(daysUntil('2026-06-15', new Date(2026, 5, 15, 0, 1))).toBe(0)
  expect(daysUntil('2026-06-14', new Date(2026, 5, 15))).toBe(-1)
})

test('counts across daylight saving changes', () => {
  expect(daysUntil('2026-12-01', new Date(2026, 1, 1))).toBe(303)
})

test('dates round-trip without a time zone shift', () => {
  expect(toDateValue(parseDate('2026-01-05'))).toBe('2026-01-05')
})

test('formats durations', () => {
  expect([15, 60, 90, 120].map(formatMinutes)).toEqual(['15 minutes', '1 hour', '1 hour 30 minutes', '2 hours'])
})
