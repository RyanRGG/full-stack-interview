import { useQuery } from '@tanstack/react-query'
import { Link, useParams } from 'react-router'
import { LoadError, Loading, TrackGlyph } from '../components/ui'
import type { Topic } from '../lib/api'
import { count } from '../lib/format'
import { profileQuery, skillsQuery } from '../lib/queries'
import { NotFoundPage } from './errors'

export function StudyPage() {
  const skills = useQuery(skillsQuery)
  const { data: profile } = useQuery(profileQuery)
  if (skills.error) return <LoadError error={skills.error} retry={skills.refetch} />
  if (!skills.data) return <Loading label="Loading tracks" />

  return (
    <>
      <title>Study · FullStackInterview</title>
      <header className="page-head">
        <h1>Study</h1>
        <p>Browse by track, or search every question.</p>
      </header>
      <div className="actions">
        <Link className="button" to="/study/questions">
          Search questions
        </Link>
        <Link className="button button-quiet" to="/study/questions?bookmarked=true">
          Bookmarks
        </Link>
      </div>
      <ul className="tracks">
        {skills.data.map((skill) => (
          <li key={skill.slug}>
            <Link className="track" to={`/study/${skill.slug}`}>
              <TrackGlyph slug={skill.slug} />
              <span>
                <strong>{skill.name}</strong>
                <small>{skill.description}</small>
              </span>
              {profile?.skills.includes(skill.slug) && <span className="tag">Yours</span>}
            </Link>
          </li>
        ))}
      </ul>
    </>
  )
}

export function TrackPage() {
  const { slug } = useParams()
  const skills = useQuery(skillsQuery)
  if (skills.error) return <LoadError error={skills.error} retry={skills.refetch} />
  if (!skills.data) return <Loading label="Loading track" />
  const skill = skills.data.find((item) => item.slug === slug)
  if (!skill) return <NotFoundPage />

  const total = skill.topics.reduce((sum, topic) => sum + topic.questions, 0)
  const groups = Map.groupBy(skill.topics, groupName)
  return (
    <>
      <title>{`${skill.name} · FullStackInterview`}</title>
      <p>
        <Link to="/study">All tracks</Link>
      </p>
      <header className="page-head">
        <h1>{skill.name}</h1>
        <p>{skill.description}</p>
      </header>
      {total > 0 ? (
        <Link className="button" to={`/study/questions?track=${skill.slug}`}>
          {total === 1 ? 'See the question' : `See all ${total} questions`}
        </Link>
      ) : (
        <p>No questions have been published for this track yet.</p>
      )}
      <div className="topic-groups">
        {[...groups].map(([name, topics]) => (
          <section key={name} className="panel">
            <h2>{name}</h2>
            <ul className="topics">
              {topics.map((topic) => (
                <li key={topic.slug}>
                  {topic.questions > 0 ? (
                    <Link to={`/study/questions?track=${skill.slug}&topic=${topic.slug}`}>{topic.name}</Link>
                  ) : (
                    topic.name
                  )}
                  {topic.questions > 0 && <small>{count(topic.questions, 'question')}</small>}
                </li>
              ))}
            </ul>
          </section>
        ))}
      </div>
    </>
  )
}

function groupName({ subtrack, tier }: Topic) {
  const name = tier === 'fundamental' ? 'Fundamentals' : 'Advanced'
  return subtrack ? `${subtrack} ${name.toLowerCase()}` : name
}
