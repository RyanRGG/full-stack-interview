// @vitest-environment node
import { Ajv2020 } from 'ajv/dist/2020.js'
import { existsSync, readdirSync, readFileSync } from 'node:fs'
import { join } from 'node:path'
import { expect, test } from 'vitest'

// The API repeats these rules. Its own tests import the same example and break it in the same ways.
const content = join(import.meta.dirname, '../../../content')
const read = (path: string) => JSON.parse(readFileSync(join(content, path), 'utf8'))
const validate = new Ajv2020({ allErrors: true, strict: true, strictRequired: false, strictTypes: false }).compile(
  read('schema/questions.v1.schema.json'),
)
const example = read('schema/example.json')

const bank = existsSync(join(content, 'questions'))
  ? readdirSync(join(content, 'questions')).filter((name) => name.endsWith('.json'))
  : []

test.each(['schema/example.json', ...bank.map((name) => `questions/${name}`)])('%s follows the schema', (path) => {
  validate(read(path))
  expect(validate.errors ?? []).toEqual([])
})

const [single, multiple, debugging, written] = [0, 1, 2, 3]
type Entry = Record<string, unknown> & { options: { correct?: boolean }[] }

test.each<[string, number, (question: Entry) => void]>([
  ['an invalid id', written, (q) => (q.id = 'Not An Id')],
  ['a version written as text', written, (q) => (q.version = '1')],
  ['a published state', written, (q) => (q.reviewState = 'published')],
  ['an unknown level', written, (q) => (q.level = 'wizard')],
  ['difficulty 6', written, (q) => (q.difficulty = 6)],
  ['an unknown format', written, (q) => (q.format = 'essay')],
  ['SQL without a dialect', written, (q) => delete q.dialect],
  ['a dialect outside SQL', multiple, (q) => (q.dialect = 'tsql')],
  ['TypeScript without a runtime', multiple, (q) => delete q.runtime],
  ['a written question without an answer', written, (q) => delete q.answer],
  ['a written question without a rubric', written, (q) => delete q.rubric],
  ['a written question with options', written, (q) => (q.options = [{ correct: true }])],
  ['a choice question without options', single, (q) => delete (q as Partial<Entry>).options],
  ['a choice question with a rubric', single, (q) => (q.rubric = ['a', 'b'])],
  ['single choice without a key', single, (q) => delete q.options[1]?.correct],
  ['single choice with two keys', single, (q) => q.options.forEach((option) => (option.correct = true))],
  ['multiple choice with one key', multiple, (q) => delete q.options[0]?.correct],
  ['multiple choice with only keys', multiple, (q) => q.options.forEach((option) => (option.correct = true))],
  ['debugging without code', debugging, (q) => (q.prompt = 'No code here')],
  ['a reference that is not https', single, (q) => (q.references = [{ title: 'x', url: 'javascript:alert(1)' }])],
  ['an unknown field', single, (q) => (q.status = 'published')],
])('the schema refuses %s', (_, index, change) => {
  const question = structuredClone(example.questions[index]) as Entry
  change(question)
  expect(validate({ schemaVersion: 1, questions: [question] })).toBe(false)
})
