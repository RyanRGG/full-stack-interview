import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Link } from 'react-router'
import { FormError, SubmitButton } from '../../components/ui'
import { ApiError, post, type ImportReport } from '../../lib/api'
import { count } from '../../lib/format'

export function ImportPage() {
  const client = useQueryClient()
  const [file, setFile] = useState<{ name: string; content: object } | null>(null)
  const [problem, setProblem] = useState<Error | null>(null)
  const run = useMutation({
    mutationFn: async (dryRun: boolean) => {
      try {
        return await post<ImportReport>(`/api/admin/questions/import?dryRun=${dryRun}`, file?.content)
      } catch (error) {
        // A refused import is a normal result here: its body lists what to fix.
        if (error instanceof ApiError && error.status === 422) return error.body as ImportReport
        throw error
      }
    },
    onSuccess: (report) => (report.dryRun ? undefined : client.invalidateQueries({ queryKey: ['admin'] })),
  })
  const report = run.data
  const ready = report?.dryRun && report.errors.length === 0 && report.created.length + report.newVersions.length > 0

  async function choose(chosen?: File) {
    run.reset()
    setProblem(null)
    setFile(null)
    if (!chosen) return
    try {
      const content: unknown = JSON.parse(await chosen.text())
      if (typeof content !== 'object' || content === null) throw new Error()
      setFile({ name: chosen.name, content })
    } catch {
      setProblem(new Error(`${chosen.name} isn't a valid JSON file.`))
    }
  }

  return (
    <>
      <title>Import questions · FullStackInterview</title>
      <p>
        <Link to="/admin/questions">Question bank</Link>
      </p>
      <header className="page-head">
        <h1>Import questions</h1>
        <p>Imported questions become drafts. Nothing reaches learners until you review and publish it.</p>
      </header>
      <div className="stack">
        <div className="field">
          <label htmlFor="file">Question file (JSON)</label>
          <input id="file" type="file" accept=".json,application/json" onChange={(event) => void choose(event.target.files?.[0])} />
        </div>
        <FormError error={problem ?? run.error} />
        {file && !ready && !(report && !report.dryRun) && (
          <SubmitButton
            type="button"
            pending={run.isPending}
            pendingLabel="Checking"
            onClick={() => !run.isPending && run.mutate(true)}
          >
            Check file
          </SubmitButton>
        )}
      </div>
      <div role="status">{report && <Report report={report} />}</div>
      {ready && (
        <SubmitButton
          type="button"
          pending={run.isPending}
          pendingLabel="Importing"
          onClick={() => !run.isPending && run.mutate(false)}
        >
          Import as drafts
        </SubmitButton>
      )}
      {report && !report.dryRun && report.errors.length === 0 && (
        <Link className="button" to="/admin/questions?status=draft">
          See drafts
        </Link>
      )}
    </>
  )
}

function Report({ report }: { report: ImportReport }) {
  if (report.errors.length > 0) {
    return (
      <section className="panel">
        <h2>{count(report.errors.length, 'problem')} to fix</h2>
        <p>Nothing was imported.</p>
        <ul className="bullets">
          {report.errors.map((error, index) => (
            <li key={index}>
              {error.location}
              {error.id && ` (${error.id})`}
              {error.field && (
                <>
                  , <code>{error.field}</code>
                </>
              )}
              : {error.message}
            </li>
          ))}
        </ul>
      </section>
    )
  }
  return (
    <section className="panel">
      <h2>{report.dryRun ? 'The file is valid' : 'Import finished'}</h2>
      {report.dryRun && <p>Nothing is saved yet.</p>}
      <dl className="facts">
        {(
          [
            ['New questions', report.created],
            ['New versions', report.newVersions],
            ['Already imported', report.unchanged],
          ] as const
        ).map(([name, keys]) => (
          <div key={name}>
            <dt>{name}</dt>
            <dd>{keys.length}</dd>
          </div>
        ))}
      </dl>
    </section>
  )
}
