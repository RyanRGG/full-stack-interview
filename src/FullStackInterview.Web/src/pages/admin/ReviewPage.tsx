import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Link, useLocation, useNavigate, useParams, useSearchParams } from 'react-router'
import { Answer, Options } from '../../components/answer'
import { Prose } from '../../components/Prose'
import { fieldError, FormError, LoadError, Loading, onSubmit, SubmitButton } from '../../components/ui'
import { ApiError, post, type AdminVersion, type QuestionContent, type RevealedAnswer, type Status } from '../../lib/api'
import { dialects, difficultyName, formats, levelName, statuses } from '../../lib/format'
import { adminQuestionQuery, skillsQuery } from '../../lib/queries'
import { NotFoundPage } from '../errors'

const checks = [
  ['correct', 'The answer is technically correct. I checked it, or ran the code.'],
  ['explanation', 'The explanation is accurate and clear.'],
  ['difficulty', 'The level and difficulty fit.'],
  ['original', 'The wording is original, not taken from another question bank.'],
  ['environment', 'The version, runtime or SQL dialect it assumes is stated and right.'],
] as const

const actions: Record<string, string> = {
  imported: 'Imported',
  created: 'Created',
  edited: 'Edited',
  submitted: 'Sent for review',
  returned: 'Returned to draft',
  published: 'Published',
  archived: 'Archived',
}

export function ReviewPage() {
  const { key = '' } = useParams()
  const [params] = useSearchParams()
  const { state } = useLocation() as { state: { search?: string } | null }
  const question = useQuery(adminQuestionQuery(key))
  const { data: skills } = useQuery(skillsQuery)
  if (question.error instanceof ApiError && question.error.status === 404) return <NotFoundPage />
  if (question.error) return <LoadError error={question.error} retry={question.refetch} />
  if (!question.data) return <Loading label="Loading question" />

  const { versions } = question.data
  const version = versions.find((item) => String(item.number) === params.get('version')) ?? versions[0]
  if (!version) return <NotFoundPage />
  const { content } = version
  const topic = skills?.flatMap((skill) => skill.topics).find((item) => item.slug === content.topic)
  const hasOpen = versions.some((item) => item.status === 'draft' || item.status === 'inReview')

  return (
    <>
      <title>{`${content.title} · Question bank · FullStackInterview`}</title>
      <p>
        <Link to={`/admin/questions?${state?.search ?? ''}`}>Question bank</Link>
      </p>
      <header className="page-head">
        <h1>{content.title}</h1>
        <p>
          <code>{key}</code>
        </p>
        <p>
          Version {version.number}, {statuses[version.status].toLowerCase()}
        </p>
      </header>
      {content.origin === 'aiDraft' && version.status !== 'published' && (
        <p className="notice">AI wrote this draft. Nobody has confirmed that it is correct.</p>
      )}
      <dl className="panel facts">
        <Fact name="Topic" value={topic?.name ?? content.topic} />
        <Fact name="Level" value={content.level && levelName(content.level)} />
        <Fact name="Difficulty" value={content.difficulty && difficultyName(content.difficulty)} />
        <Fact name="Format" value={content.format && formats[content.format]} />
        <Fact name="Dialect" value={content.dialect && dialects[content.dialect]} />
        <Fact name="Runtime" value={content.runtime} />
        <Fact name="Tags" value={content.tags.join(', ')} />
        <Fact name="Know first" value={content.prerequisites.join(', ')} />
      </dl>
      <section aria-labelledby="prompt">
        <h2 id="prompt">Question</h2>
        <Prose text={content.prompt ?? ''} />
        {content.hint && (
          <>
            <h3>Hint</h3>
            <Prose text={content.hint} />
          </>
        )}
        {content.options.length > 0 && (
          <Options
            options={content.options.map((option) => option.text ?? '')}
            multiple={content.format === 'multipleChoice'}
            chosen={content.options.flatMap((option, index) => (option.correct ? [index] : []))}
            onChoose={() => undefined}
            answer={revealed(content)}
          />
        )}
      </section>
      <section className="panel" aria-labelledby="answer">
        <h2 id="answer">Answer</h2>
        <Answer answer={revealed(content)} />
      </section>
      <Actions
        key={`${version.number}/${version.revision}`}
        questionKey={key}
        version={version}
        canRevise={version === versions[0] && !hasOpen}
      />
      <section aria-labelledby="history">
        <h2 id="history">History</h2>
        {versions.map((item) => (
          <div key={item.number} className="stack">
            <h3>
              {item === version ? (
                `Version ${item.number}, ${statuses[item.status].toLowerCase()}`
              ) : (
                <Link to={`/admin/questions/${key}?version=${item.number}`} state={state}>
                  Version {item.number}, {statuses[item.status].toLowerCase()}
                </Link>
              )}
            </h3>
            <ul className="bullets">
              {item.events.map((event, index) => (
                <li key={index}>
                  {actions[event.action] ?? event.action}{' '}
                  {new Date(event.at).toLocaleString(undefined, { dateStyle: 'medium', timeStyle: 'short' })}
                  {event.by && ` by ${event.by}`}
                </li>
              ))}
            </ul>
          </div>
        ))}
      </section>
    </>
  )
}

function Fact({ name, value }: { name: string; value: string | number | null | undefined }) {
  return value ? (
    <div>
      <dt>{name}</dt>
      <dd>{value}</dd>
    </div>
  ) : null
}

const revealed = (content: QuestionContent): RevealedAnswer => ({
  options: content.options,
  rubric: content.rubric.map((point) => point ?? ''),
  answer: content.answer,
  explanation: content.explanation ?? '',
  references: content.references,
})

function Actions({ questionKey, version, canRevise }: { questionKey: string; version: AdminVersion; canRevise: boolean }) {
  const client = useQueryClient()
  const navigate = useNavigate()
  const path = `/api/admin/questions/${questionKey}/versions`
  // Publishing changes what learners see, so their lists and counts are refreshed too.
  const refresh = () =>
    Promise.all(['admin', 'questions', 'skills'].map((name) => client.invalidateQueries({ queryKey: [name] })))
  const move = useMutation({
    mutationFn: (body: { status: Status; checks?: string[] }) =>
      post(`${path}/${version.number}/status`, { revision: version.revision, ...body }),
    onSettled: refresh,
  })
  const revise = useMutation({
    mutationFn: () => post(path),
    onSuccess: async () => {
      await refresh()
      await navigate(`/admin/questions/${questionKey}/edit`)
    },
  })
  const pending = move.isPending || revise.isPending
  const button = (label: string, run: () => void, className = 'button button-quiet') => (
    <button type="button" className={className} aria-disabled={pending} onClick={() => !pending && run()}>
      {label}
    </button>
  )

  return (
    <section className="stack" aria-labelledby="actions">
      <h2 id="actions">{version.status === 'inReview' ? 'Review' : 'Next step'}</h2>
      <FormError error={move.error ?? revise.error} />
      {version.status === 'draft' && (
        <div className="actions">
          {button('Send for review', () => move.mutate({ status: 'inReview' }), 'button')}
          <Link className="button button-quiet" to={`/admin/questions/${questionKey}/edit`}>
            Edit
          </Link>
          <Archive pending={pending} onArchive={() => move.mutate({ status: 'archived' })} />
        </div>
      )}
      {version.status === 'inReview' && (
        <>
          <PublishForm
            pending={pending}
            error={fieldError(move.error, 'checks')}
            onPublish={(confirmed) => move.mutate({ status: 'published', checks: confirmed })}
          />
          <div className="actions">
            {button('Return to draft', () => move.mutate({ status: 'draft' }))}
            <Archive pending={pending} onArchive={() => move.mutate({ status: 'archived' })} />
          </div>
        </>
      )}
      {version.status === 'published' && <p>Learners can see this version. To change it, start a new one.</p>}
      {(canRevise || version.status === 'published') && (
        <div className="actions">
          {canRevise && button('Start a new version', () => revise.mutate(), 'button')}
          {version.status === 'published' && (
            <Archive pending={pending} onArchive={() => move.mutate({ status: 'archived' })} />
          )}
        </div>
      )}
      {version.status === 'archived' && !canRevise && <p>This version was archived and can't be changed.</p>}
    </section>
  )
}

function PublishForm({
  pending,
  error,
  onPublish,
}: {
  pending: boolean
  error?: string
  onPublish: (checks: string[]) => void
}) {
  return (
    <form
      className="panel"
      onSubmit={onSubmit(pending, (data) => onPublish(data.getAll('check').map(String)))}
    >
      <fieldset aria-describedby={error && 'checks-error'}>
        <legend>Confirm before publishing</legend>
        {checks.map(([value, text]) => (
          <label className="check" key={value}>
            <input type="checkbox" name="check" value={value} required />
            {text}
          </label>
        ))}
        {error && (
          <p className="field-error" id="checks-error">
            {error}
          </p>
        )}
      </fieldset>
      <SubmitButton pending={pending} pendingLabel="Saving">
        Publish to learners
      </SubmitButton>
    </form>
  )
}

/** Archiving a published question takes it away from learners, so it asks once more. */
function Archive({ pending, onArchive }: { pending: boolean; onArchive: () => void }) {
  const [asking, setAsking] = useState(false)
  return asking ? (
    <button type="button" className="button button-danger" autoFocus aria-disabled={pending} onClick={() => !pending && onArchive()}>
      Yes, archive this version
    </button>
  ) : (
    <button type="button" className="button button-quiet" onClick={() => setAsking(true)}>
      Archive
    </button>
  )
}
