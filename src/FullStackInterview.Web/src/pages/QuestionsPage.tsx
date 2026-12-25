import { useQuery } from '@tanstack/react-query'
import { Link } from 'react-router'
import { LoadError, Loading, Pager, Select, TrackGlyph } from '../components/ui'
import type { QuestionRow, Skill } from '../lib/api'
import { useFilters } from '../lib/filters'
import { count, dialects, difficultyName, formats, levelName, levels } from '../lib/format'
import { questionsQuery, skillsQuery } from '../lib/queries'
import { SearchForm } from '../components/SearchForm'

const names = ['q', 'track', 'topic', 'level', 'difficulty', 'format', 'dialect', 'bookmarked'] as const

export function QuestionsPage() {
  const filters = useFilters(names)
  const questions = useQuery(questionsQuery(filters.search))
  const { data: skills } = useQuery(skillsQuery)
  const hidden = names.slice(1).filter((name) => filters.value(name)).length

  return (
    <>
      <title>Questions · FullStackInterview</title>
      <p>
        <Link to="/study">Study</Link>
      </p>
      <header className="page-head">
        <h1>{filters.value('bookmarked') ? 'Bookmarked questions' : 'Questions'}</h1>
      </header>
      <div className="stack">
        <SearchForm label="Search questions" value={filters.value('q')} onSearch={(q) => filters.update({ q })} />
        <details className="filters">
          <summary>{hidden ? `Filters (${hidden} on)` : 'Filters'}</summary>
          <Filters filters={filters} skills={skills ?? []} />
        </details>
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
          {questions.data.items.length === 0 && <Empty filtered={filters.active > 0} clear={filters.clear} />}
          <ul className="rows">
            {questions.data.items.map((row) => (
              <Row key={row.key} row={row} search={filters.search} />
            ))}
          </ul>
          <Pager page={questions.data} onPage={(page) => filters.update({ page: String(page) })} />
        </section>
      )}
    </>
  )
}

function Row({ row, search }: { row: QuestionRow; search: string }) {
  return (
    <li>
      <Link className="track" to={`/study/questions/${row.key}`} state={{ search }}>
        <TrackGlyph slug={row.track} />
        <span>
          <strong>{row.title}</strong>
          <small>
            {[row.topic, levelName(row.level), difficultyName(row.difficulty), formats[row.format]].join(' · ')}
            {row.dialect && ` · ${dialects[row.dialect]}`}
          </small>
        </span>
        {row.bookmarked && <span className="tag">Saved</span>}
      </Link>
    </li>
  )
}

function Empty({ filtered, clear }: { filtered: boolean; clear: () => void }) {
  if (!filtered) return <p>No questions have been published yet. They appear here once they have been reviewed.</p>
  return (
    <>
      <p>Nothing matches. Try fewer filters or a different search.</p>
      <button type="button" className="button button-quiet" onClick={clear}>
        Clear search and filters
      </button>
    </>
  )
}

function Filters({ filters, skills }: { filters: ReturnType<typeof useFilters>; skills: Skill[] }) {
  const track = filters.value('track')
  const chosen = skills.filter((skill) => !track || skill.slug === track)
  const field = (name: string) => ({
    value: filters.value(name),
    onChange: (event: { target: { value: string } }) => filters.update({ [name]: event.target.value }),
  })
  return (
    <div className="filter-grid">
      <Select
        label="Track"
        {...field('track')}
        // A topic or dialect from another track would leave nothing to show.
        onChange={(event) => filters.update({ track: event.target.value, topic: '', dialect: '' })}
        options={[['', 'All tracks'], ...skills.map((skill): [string, string] => [skill.slug, skill.name])]}
      />
      <Select
        label="Topic"
        {...field('topic')}
        options={[
          ['', 'All topics'],
          ...chosen.flatMap((skill) => skill.topics.map((topic): [string, string] => [topic.slug, topic.name])),
        ]}
      />
      <Select
        label="Level"
        {...field('level')}
        options={[['', 'All levels'], ...levels.map((level): [string, string] => [level.value, level.name])]}
      />
      <Select
        label="Difficulty"
        {...field('difficulty')}
        options={[['', 'Any'], ...[1, 2, 3, 4, 5].map((n): [string, string] => [String(n), `${n} of 5`])]}
      />
      <Select label="Format" {...field('format')} options={[['', 'All formats'], ...Object.entries(formats)]} />
      {(!track || track === 'sql') && (
        <Select label="SQL dialect" {...field('dialect')} options={[['', 'Any'], ...Object.entries(dialects)]} />
      )}
      <label className="check">
        <input
          type="checkbox"
          checked={filters.value('bookmarked') === 'true'}
          onChange={(event) => filters.update({ bookmarked: event.target.checked ? 'true' : '' })}
        />
        Bookmarked only
      </label>
    </div>
  )
}
