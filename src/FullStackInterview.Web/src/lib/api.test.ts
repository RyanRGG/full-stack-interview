import { expect, test } from 'vitest'
import { serve } from '../test-server'
import { ApiError, getSession, post } from './api'

test('refreshes a stale CSRF token once and repeats the request', async () => {
  let token = 'old'
  const calls = serve({
    'GET /api/auth/session': () => ({ body: { user: null, csrfToken: token } }),
    'POST /api/x': (_, headers) =>
      headers.get('X-CSRF-Token') === 'new' ? {} : { status: 400, body: { title: 'Stale', code: 'csrf' } },
  })
  await getSession()
  token = 'new'

  await post('/api/x', { a: 1 })

  expect(calls.map((call) => call.key)).toEqual([
    'GET /api/auth/session',
    'POST /api/x',
    'GET /api/auth/session',
    'POST /api/x',
  ])
})

test('reports validation errors by field', async () => {
  serve({
    'GET /api/auth/session': () => ({ body: { user: null, csrfToken: 't' } }),
    'POST /api/x': () => ({ status: 400, body: { errors: { email: ['Enter an email.'] } } }),
  })
  const error = await post('/api/x').catch((reason: unknown) => reason)
  expect(error).toBeInstanceOf(ApiError)
  expect((error as ApiError).fields).toEqual({ email: 'Enter an email.' })
})
