import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Link, Navigate, useNavigate, useParams } from 'react-router'
import { Field, fieldError, FormError, LoadError, Loading, onSubmit, Select, SubmitButton, TextArea } from '../../components/ui'
import { ApiError, post, put, type Dialect, type Format, type Level, type Origin, type QuestionContent } from '../../lib/api'
import { dialects, formats, levels } from '../../lib/format'
import { adminQuestionQuery, skillsQuery } from '../../lib/queries'
import { NotFoundPage } from '../errors'

const blankOption = { text: '', correct: false, rationale: null }
const blank: QuestionContent = {
  topic: null,
  level: null,
  difficulty: null,
  format: 'singleChoice',
  dialect: null,
  runtime: null,
  origin: 'human',
  title: null,
  prompt: null,
  hint: null,
  options: [blankOption, blankOption],
  rubric: [],
  answer: null,
  explanation: null,
  tags: [],
  prerequisites: [],
  references: [],
}

export function NewQuestionPage() {
  return <Editor heading="Write a question" content={blank} save={(key, content) => post('/api/admin/questions', { key, content })} />
}

export function EditQuestionPage() {
  const { key = '' } = useParams()
  const question = useQuery(adminQuestionQuery(key))
  if (question.error instanceof ApiError && question.error.status === 404) return <NotFoundPage />
  if (question.error) return <LoadError error={question.error} retry={question.refetch} />
  if (!question.data) return <Loading label="Loading question" />
  const draft = question.data.versions.find((version) => version.status === 'draft')
  if (!draft) return <Navigate to={`/admin/questions/${key}`} replace />
  return (
    <Editor
      heading={`Edit version ${draft.number}`}
      questionKey={key}
      content={draft.content}
      revision={draft.revision}
      save={(_, content, revision) =>
        put<undefined>(`/api/admin/questions/${key}/versions/${draft.number}`, { revision, content })
      }
    />
  )
}

function Editor({
  heading,
  questionKey,
  content,
  revision = 0,
  save,
}: {
  heading: string
  questionKey?: string
  content: QuestionContent
  revision?: number
  save: (key: string, content: QuestionContent, revision: number) => Promise<undefined>
}) {
  const client = useQueryClient()
  const navigate = useNavigate()
  const skills = useQuery(skillsQuery)
  // Taken once: a background refresh must not replace unsaved text or hide someone else's change.
  const [opened] = useState(revision)
  const [value, setValue] = useState(content)
  const [options, setOptions] = useState(content.options.length > 0)
  const mutation = useMutation({
    mutationFn: async ({ key, next }: { key: string; next: QuestionContent }) => {
      await save(key, next, opened)
      return key
    },
    onSuccess: async (key) => {
      await client.invalidateQueries({ queryKey: ['admin'] })
      await navigate(`/admin/questions/${key}`)
    },
  })
  const error = (name: string) => fieldError(mutation.error, name)
  const set = (change: Partial<QuestionContent>) => setValue((old) => ({ ...old, ...change }))
  const setOption = (index: number, change: Partial<QuestionContent['options'][number]>) =>
    set({ options: value.options.map((option, item) => (item === index ? { ...option, ...change } : option)) })

  if (skills.error) return <LoadError error={skills.error} retry={skills.refetch} />
  if (!skills.data) return <Loading label="Loading topics" />
  const track = skills.data.find((skill) => skill.topics.some((topic) => topic.slug === value.topic))?.slug
  const choice = value.format === 'singleChoice' || value.format === 'multipleChoice'
  const withOptions = choice || (value.format !== 'written' && options)

  const submit = (data: FormData) => {
    const text = (name: string) => String(data.get(name) ?? '')
    const lines = (name: string) =>
      text(name)
        .split('\n')
        .map((line) => line.trim())
        .filter(Boolean)
    mutation.mutate({
      key: questionKey ?? text('key').trim(),
      next: {
        ...value,
        dialect: track === 'sql' ? value.dialect : null,
        title: text('title'),
        runtime: text('runtime'),
        prompt: text('prompt'),
        hint: text('hint'),
        answer: text('answer'),
        explanation: text('explanation'),
        options: withOptions ? value.options : [],
        rubric: withOptions ? [] : lines('rubric'),
        tags: text('tags').split(/[\s,]+/).filter(Boolean),
        prerequisites: text('prerequisites').split(/[\s,]+/).filter(Boolean),
        references: lines('references').map((line) => {
          const at = line.lastIndexOf('|')
          return { title: line.slice(0, Math.max(at, 0)).trim(), url: line.slice(at + 1).trim() }
        }),
      },
    })
  }

  return (
    <>
      <title>{`${heading} · FullStackInterview`}</title>
      <p>
        <Link to={questionKey ? `/admin/questions/${questionKey}` : '/admin/questions'}>Cancel</Link>
      </p>
      <header className="page-head">
        <h1>{heading}</h1>
        <p>Text can use blank lines, "- " lists, `code` and ``` code blocks. HTML is shown as text.</p>
      </header>
      <form onSubmit={onSubmit(mutation.isPending, submit)} noValidate>
        {!questionKey && (
          <Field
            label="Id"
            name="key"
            hint="Permanent. Lowercase words with hyphens, such as js-map-this."
            autoCapitalize="none"
            autoComplete="off"
            spellCheck={false}
            error={error('key')}
          />
        )}
        <Field label="Title" name="title" defaultValue={value.title ?? ''} maxLength={120} error={error('title')} />
        <div className="filter-grid">
          <Select
            label="Topic"
            value={value.topic ?? ''}
            onChange={(event) => set({ topic: event.target.value || null })}
            options={[
              ['', 'Choose a topic'],
              ...skills.data.flatMap((skill) =>
                skill.topics.map((topic): [string, string] => [topic.slug, `${skill.name}: ${topic.name}`]),
              ),
            ]}
            error={error('topic')}
          />
          <Select
            label="Level"
            value={value.level ?? ''}
            onChange={(event) => set({ level: (event.target.value || null) as Level | null })}
            options={[['', 'Choose a level'], ...levels.map((level): [string, string] => [level.value, level.name])]}
            error={error('level')}
          />
          <Select
            label="Difficulty"
            value={value.difficulty ?? ''}
            onChange={(event) => set({ difficulty: Number(event.target.value) || null })}
            options={[['', 'Choose a difficulty'], ...[1, 2, 3, 4, 5].map((n): [string, string] => [String(n), `${n} of 5`])]}
            error={error('difficulty')}
          />
          <Select
            label="Format"
            value={value.format ?? ''}
            onChange={(event) => set({ format: event.target.value as Format })}
            options={Object.entries(formats)}
            error={error('format')}
          />
          {track === 'sql' && (
            <Select
              label="SQL dialect"
              value={value.dialect ?? ''}
              onChange={(event) => set({ dialect: (event.target.value || null) as Dialect | null })}
              options={[['', 'Choose a dialect'], ...Object.entries(dialects)]}
              error={error('dialect')}
            />
          )}
          <Select
            label="Written by"
            value={value.origin ?? ''}
            onChange={(event) => set({ origin: event.target.value as Origin })}
            options={[
              ['human', 'A person'],
              ['aiDraft', 'AI'],
            ]}
            error={error('origin')}
          />
        </div>
        <Field
          label="Version or runtime it assumes"
          name="runtime"
          hint="Required for TypeScript, such as: TypeScript 6, strict"
          defaultValue={value.runtime ?? ''}
          maxLength={80}
          error={error('runtime')}
        />
        <TextArea label="Question" name="prompt" rows={8} defaultValue={value.prompt ?? ''} error={error('prompt')} />
        <TextArea label="Hint (optional)" name="hint" rows={2} defaultValue={value.hint ?? ''} error={error('hint')} />
        {!choice && value.format !== 'written' && (
          <label className="check">
            <input type="checkbox" checked={options} onChange={(event) => setOptions(event.target.checked)} />
            Offer options to choose from
          </label>
        )}
        {withOptions ? (
          <fieldset className="stack" aria-describedby={error('options') && 'options-error'}>
            <legend>Options</legend>
            {value.options.map((option, index) => (
              <div className="panel stack" key={index}>
                <TextArea
                  label={`Option ${index + 1}`}
                  rows={2}
                  value={option.text ?? ''}
                  onChange={(event) => setOption(index, { text: event.target.value })}
                />
                <label className="check">
                  <input
                    type="checkbox"
                    checked={option.correct}
                    onChange={(event) => setOption(index, { correct: event.target.checked })}
                  />
                  Option {index + 1} is correct
                </label>
                <TextArea
                  label={`Why option ${index + 1} is right or wrong (optional)`}
                  rows={2}
                  value={option.rationale ?? ''}
                  onChange={(event) => setOption(index, { rationale: event.target.value })}
                />
                <button
                  type="button"
                  className="button button-quiet"
                  onClick={() => set({ options: value.options.filter((_, item) => item !== index) })}
                >
                  Remove option {index + 1}
                </button>
              </div>
            ))}
            {value.options.length < 6 && (
              <button
                type="button"
                className="button button-quiet"
                onClick={() => set({ options: [...value.options, blankOption] })}
              >
                Add an option
              </button>
            )}
            {error('options') && (
              <p className="field-error" id="options-error">
                {error('options')}
              </p>
            )}
          </fieldset>
        ) : (
          <TextArea
            label="Rubric"
            name="rubric"
            hint="One point per line, 2 to 8 points."
            rows={5}
            defaultValue={value.rubric.join('\n')}
            error={error('rubric')}
          />
        )}
        <TextArea
          label={withOptions ? 'Worked answer (optional)' : 'Model answer'}
          name="answer"
          rows={5}
          defaultValue={value.answer ?? ''}
          error={error('answer')}
        />
        <TextArea label="Explanation" name="explanation" rows={8} defaultValue={value.explanation ?? ''} error={error('explanation')} />
        <Field
          label="Tags"
          name="tags"
          hint="Separated by commas. Learners can search these, so don't give the answer away."
          defaultValue={value.tags.join(', ')}
          error={error('tags')}
        />
        <Field
          label="Topics to know first"
          name="prerequisites"
          hint="Topic ids separated by commas, such as sql-joins."
          defaultValue={value.prerequisites.join(', ')}
          error={error('prerequisites')}
        />
        <TextArea
          label="References"
          name="references"
          hint="One per line: Title | https://address"
          rows={3}
          defaultValue={value.references.map((reference) => `${reference.title} | ${reference.url}`).join('\n')}
          error={error('references')}
        />
        <FormError error={mutation.error} />
        <SubmitButton pending={mutation.isPending} pendingLabel="Saving">
          Save draft
        </SubmitButton>
      </form>
    </>
  )
}
