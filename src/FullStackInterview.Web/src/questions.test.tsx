import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, test } from 'vitest'
import { Prose } from './components/Prose'
import { open } from './test-app'

const row = {
  key: 'q-one',
  title: 'First question',
  track: 'sql',
  topic: 'Joins',
  subtrack: null,
  level: 'mid',
  difficulty: 2,
  format: 'multipleChoice',
  dialect: 'postgresql',
  bookmarked: false,
}
const question = {
  ...row,
  version: 3,
  topic: { slug: 'j', name: 'Joins' },
  runtime: null,
  prompt: 'Which are `right`?',
  hint: 'Think.',
  options: ['Alpha', 'Beta', 'Gamma'],
  tags: [],
  prerequisites: [],
}
const answer = {
  options: [
    { correct: true, rationale: null },
    { correct: true, rationale: null },
    { correct: false, rationale: 'Gamma is unrelated.' },
  ],
  rubric: [],
  answer: null,
  explanation: 'Because of the join.',
  references: [],
}
const learner = { email: 'a@example.com', isAdmin: false, onboarded: true }
const admin = { ...learner, isAdmin: true }

test('an answer is requested only when the learner asks, and then marked against their choice', async () => {
  const calls = open('/study/questions/q-one', learner, {
    'GET /api/questions/q-one': () => ({ body: question }),
    'POST /api/questions/q-one/reveal': () => ({ body: answer }),
  })
  await userEvent.click(await screen.findByRole('checkbox', { name: 'Alpha' }))
  await userEvent.click(screen.getByRole('checkbox', { name: 'Gamma' }))
  expect(calls.some((call) => call.key.includes('reveal'))).toBe(false)

  await userEvent.click(screen.getByRole('button', { name: 'Show answer' }))

  expect(await screen.findByRole('heading', { name: 'Not quite' })).toHaveFocus()
  expect(calls.find((call) => call.key.includes('reveal'))?.body).toEqual({ version: 3 })
  expect(screen.getByRole('checkbox', { name: 'Alpha Correct' })).toBeDisabled()
  expect(screen.getByRole('checkbox', { name: 'Beta Correct, not chosen' })).not.toBeChecked()
  expect(screen.getByRole('checkbox', { name: 'Gamma Not correct Gamma is unrelated.' })).toBeChecked()
  expect(screen.getByText('Because of the join.')).toBeInTheDocument()
})

test('a question that changed meanwhile can be reloaded', async () => {
  let version = 3
  open('/study/questions/q-one', learner, {
    'GET /api/questions/q-one': () => ({ body: { ...question, version, title: `Version ${version}` } }),
    'POST /api/questions/q-one/reveal': () => ({ status: 409, body: { title: 'This question was updated.' } }),
  })
  await userEvent.click(await screen.findByRole('button', { name: 'Show answer' }))
  expect(await screen.findByRole('alert')).toHaveTextContent('This question was updated.')
  version = 4
  await userEvent.click(screen.getByRole('button', { name: 'Load the new version' }))
  expect(await screen.findByRole('heading', { name: 'Version 4' })).toBeInTheDocument()
  expect(screen.queryByRole('alert')).not.toBeInTheDocument()
})

test('search and filters go to the server, and an empty result can be cleared', async () => {
  const page = (items: object[]) => () => ({ body: { items, total: items.length, page: 1, pageSize: 20 } })
  open('/study/questions?track=sql&unknown=1', learner, {
    'GET /api/questions?track=sql': page([row]),
    'GET /api/questions?track=sql&q=locks': page([]),
    'GET /api/questions?': page([row, { ...row, key: 'q-two', title: 'Second question' }]),
  })
  expect(await screen.findByRole('link', { name: /First question/ })).toBeInTheDocument()
  await userEvent.type(screen.getByLabelText('Search questions'), ' locks {Enter}')
  expect(await screen.findByText(/Nothing matches/)).toBeInTheDocument()
  await userEvent.click(screen.getByRole('button', { name: 'Clear search and filters' }))
  expect(await screen.findByRole('heading', { name: '2 questions' })).toBeInTheDocument()
  expect(screen.getByLabelText('Search questions')).toHaveValue('')
})

test('an import is checked first, and its problems are listed', async () => {
  const report = { dryRun: true, created: [], newVersions: [], unchanged: [], errors: [] as object[] }
  let result: { status?: number; body: object } = {
    status: 422,
    body: { ...report, errors: [{ location: 'File: question 1', id: 'q-one', field: 'level', message: 'Use one of: junior.' }] },
  }
  const calls = open('/admin/import', admin, {
    'POST /api/admin/questions/import?dryRun=true': () => result,
    'POST /api/admin/questions/import?dryRun=false': () => ({ body: { ...report, dryRun: false, created: ['q-one'] } }),
  })
  const input = await screen.findByLabelText('Question file (JSON)')
  await userEvent.upload(input, new File(['nope'], 'bad.json', { type: 'application/json' }))
  expect(await screen.findByRole('alert')).toHaveTextContent("bad.json isn't a valid JSON file.")

  const good = new File(['{"schemaVersion":1}'], 'good.json', { type: 'application/json' })
  await userEvent.upload(input, good)
  await userEvent.click(await screen.findByRole('button', { name: 'Check file' }))
  expect(await screen.findByRole('heading', { name: '1 problem to fix' })).toBeInTheDocument()
  expect(screen.queryByRole('button', { name: 'Import as drafts' })).not.toBeInTheDocument()

  result = { body: { ...report, created: ['q-one'] } }
  await userEvent.click(screen.getByRole('button', { name: 'Check file' }))
  await userEvent.click(await screen.findByRole('button', { name: 'Import as drafts' }))
  expect(await screen.findByRole('heading', { name: 'Import finished' })).toBeInTheDocument()
  expect(calls.at(-1)?.body ?? calls.find((call) => call.key.endsWith('dryRun=false'))?.body).toEqual({ schemaVersion: 1 })
})

test('question text shows code and lists, and never becomes HTML', () => {
  render(<Prose text={'Read `a < b`.\n\n- one\n- two\n\n```js\nlet x = 1\n\nx++\n```\n\n<img src=x onerror=alert(1)>'} />)
  expect(screen.getByText('a < b').tagName).toBe('CODE')
  expect(within(screen.getByRole('list')).getAllByRole('listitem')).toHaveLength(2)
  expect(screen.getByRole('group', { name: 'js code' })).toHaveTextContent('let x = 1 x++')
  expect(document.querySelector('img')).toBeNull()
  expect(screen.getByText('<img src=x onerror=alert(1)>')).toBeInTheDocument()
})
