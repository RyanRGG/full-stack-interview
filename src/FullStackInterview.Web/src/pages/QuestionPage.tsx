import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useRef, useState } from 'react'
import { Link, useLocation, useParams } from 'react-router'
import { Answer, Options } from '../components/answer'
import { Prose } from '../components/Prose'
import { FormError, LoadError, Loading, SubmitButton, TextArea } from '../components/ui'
import { ApiError, post, put, remove, type RevealedAnswer, type StudyQuestion } from '../lib/api'
import { dialects, difficultyName, formats, levelName } from '../lib/format'
import { questionQuery } from '../lib/queries'
import { NotFoundPage } from './errors'

export function QuestionPage() {
  const { key = '' } = useParams()
  const question = useQuery(questionQuery(key))
  if (question.error instanceof ApiError && question.error.status === 404) return <NotFoundPage />
  if (question.error && !question.data) return <LoadError error={question.error} retry={question.refetch} />
  if (!question.data) return <Loading label="Loading question" />
  // The key drops an earlier answer when the question or its version changes.
  return <Study key={`${key}/${question.data.version}`} question={question.data} reload={() => void question.refetch()} />
}

function Study({ question, reload }: { question: StudyQuestion; reload: () => void }) {
  const { state } = useLocation() as { state: { search?: string } | null }
  const [chosen, setChosen] = useState<number[]>([])
  const heading = useRef<HTMLHeadingElement>(null)
  // Kept in this page only. The answer is asked for again after leaving.
  const reveal = useMutation({
    mutationFn: () => post<RevealedAnswer>(`/api/questions/${question.key}/reveal`, { version: question.version }),
  })
  const answer = reveal.data
  useEffect(() => {
    if (answer) heading.current?.focus()
  }, [answer])

  const outdated = reveal.error instanceof ApiError && reveal.error.status === 409
  return (
    <>
      <title>{`${question.title} · FullStackInterview`}</title>
      <p>
        <Link to={`/study/questions?${state?.search ?? `track=${question.track}`}`}>Back to questions</Link>
      </p>
      <header className="page-head">
        <h1>{question.title}</h1>
        <p>
          {[
            question.topic.name,
            levelName(question.level),
            difficultyName(question.difficulty),
            formats[question.format],
          ].join(' · ')}
        </p>
        {(question.dialect || question.runtime) && (
          <p>Applies to {[question.dialect && dialects[question.dialect], question.runtime].filter(Boolean).join(', ')}</p>
        )}
      </header>
      <BookmarkButton question={question} />
      <Prose text={question.prompt} />
      {question.hint && (
        <details>
          <summary>Show a hint</summary>
          <Prose text={question.hint} />
        </details>
      )}
      {question.options.length > 0 ? (
        <Options
          options={question.options}
          multiple={question.format === 'multipleChoice'}
          chosen={chosen}
          onChoose={setChosen}
          answer={answer}
        />
      ) : (
        <TextArea
          label="Your answer (optional)"
          hint="For your own comparison. It isn't saved or sent."
          rows={5}
          autoComplete="off"
        />
      )}
      {answer ? (
        <section className="panel" aria-labelledby="answer">
          <h2 id="answer" ref={heading} tabIndex={-1}>
            {question.options.length > 0 ? verdict(answer, chosen) : 'Compare your answer'}
          </h2>
          <Answer answer={answer} />
        </section>
      ) : (
        <div className="stack">
          <FormError error={reveal.error} />
          {outdated ? (
            <button type="button" className="button" onClick={reload}>
              Load the new version
            </button>
          ) : (
            <SubmitButton
              type="button"
              pending={reveal.isPending}
              pendingLabel="Loading answer"
              onClick={() => !reveal.isPending && reveal.mutate()}
            >
              Show answer
            </SubmitButton>
          )}
        </div>
      )}
      <footer className="stack">
        {question.prerequisites.length > 0 && (
          <p>
            Helps to know first:{' '}
            {question.prerequisites.map((topic, index) => (
              <span key={topic.slug}>
                {index > 0 && ', '}
                <Link to={`/study/questions?topic=${topic.slug}`}>{topic.name}</Link>
              </span>
            ))}
          </p>
        )}
      </footer>
    </>
  )
}

function verdict(answer: RevealedAnswer, chosen: number[]) {
  if (chosen.length === 0) return 'Answer'
  const right = answer.options.every((option, index) => option.correct === chosen.includes(index))
  return right ? "That's right" : 'Not quite'
}

function BookmarkButton({ question }: { question: StudyQuestion }) {
  const client = useQueryClient()
  const query = questionQuery(question.key)
  const toggle = useMutation({
    mutationFn: (save: boolean) => {
      const path = `/api/questions/${question.key}/bookmark`
      return save ? put<undefined>(path, {}) : remove(path)
    },
    onSuccess: (_, save) => {
      client.setQueryData(query.queryKey, (old) => old && { ...old, bookmarked: save })
      return client.invalidateQueries({ queryKey: ['questions', 'list'] })
    },
  })
  return (
    <div className="stack">
      <button
        type="button"
        className="button button-quiet"
        aria-pressed={question.bookmarked}
        aria-disabled={toggle.isPending}
        onClick={() => !toggle.isPending && toggle.mutate(!question.bookmarked)}
      >
        {question.bookmarked ? 'Bookmarked' : 'Bookmark'}
      </button>
      <FormError error={toggle.error} />
    </div>
  )
}
