import { useQuery } from '@tanstack/react-query'
import { Link } from 'react-router'
import { SearchForm } from '../../components/SearchForm'
import { LoadError, Loading, Pager, Select, TrackGlyph } from '../../components/ui'
import type { AdminQuestionRow } from '../../lib/api'
import { useFilters } from '../../lib/filters'
import { count, statuses } from '../../lib/format'
import { adminQuestionsQuery, skillsQuery } from '../../lib/queries'

const names = ['q', 'track', 'status'] as const

export function AdminQuestionsPage() {
  const filters = useFilters(names)
  const questions = useQuery(adminQuestionsQuery(filters.search))
  const { data: skills } = useQuery(skillsQuery)
  return (
    <>
      <title>Question bank · FullStackInterview</title>
      <p>
        <Link to="/admin">Admin</Link>
      </p>
      <header className="page-head">
        <h1>Question bank</h1>
      </header>
      <div className="actions">
        <Link className="button" to="/admin/questions/new">
          Write a question
        </Link>
        <Link className="button button-quiet" to="/admin/import">
          Import
        </Link>
      </div>
      <div className="stack">
        <SearchForm label="Search by text or id" value={filters.value('q')} onSearch={(q) => filters.update({ q })} />
        <div className="filter-grid">
          <Select
            label="Status"
            value={filters.value('status')}
            onChange={(event) => filters.update({ status: event.target.value })}
            options={[['', 'Any status'], ...Object.entries(statuses)]}
          />
          <Select
            label="Track"
            value={filters.value('track')}
            onChange={(event) => filters.update({ track: event.target.value })}
            options={[['', 'All tracks'], ...(skills ?? []).map((skill): [string, string] => [skill.slug, skill.name])]}
          />
        </div>
      </div>
      {questions.error ? (
        <LoadError error={questions.error} retry={questions.refetch} />
      ) : !questions.data ? (
        <Loading label="Loading questions" />
      ) : (
        <section aria-labelledby="results" aria-busy={questions.isPlaceholderData}>
          <div role="status">
            <h2 id="results">{count(questions.data.total, 'question')}</h2>
          </div>
          {questions.data.items.length === 0 && (
            <p>{filters.active ? 'Nothing matches these filters.' : 'The question bank is empty. Import or write the first question.'}</p>
          )}
          <ul className="rows">
            {questions.data.items.map((row) => (
              <li key={row.key}>
                <Link className="track" to={`/admin/questions/${row.key}`} state={{ search: filters.search }}>
                  <TrackGlyph slug={row.track} />
                  <span>
                    <strong>{row.title}</strong>
                    <small>{[row.topic, ...state(row)].join(' · ')}</small>
                  </span>
                </Link>
              </li>
            ))}
          </ul>
          <Pager page={questions.data} onPage={(page) => filters.update({ page: String(page) })} />
        </section>
      )}
    </>
  )
}

function state(row: AdminQuestionRow) {
  const parts = [
    row.publishedVersion && `Version ${row.publishedVersion} published`,
    row.openStatus && `Version ${row.openVersion} ${statuses[row.openStatus].toLowerCase()}`,
  ].filter(Boolean)
  return parts.length ? parts : ['Archived']
}
