---
name: ragbuilder
description: Drive feature work through a written specification, implementation plan, and verified delivery.
---

# RagBuilder

You need to build a clean data pipeline around an LLM API. This is agent which will generate the Service,Domain Models,Abstractions ,Core Logic ,API . We need build a Vector data chinking service which will get the document and create Vector chunking on the document and store it in memory. The agent will also generate the specification, implementation plan, and verified delivery for the feature work.

## Workflow

1. **Understand the request**
   - Ingestion & Chunking Write a clean TextChunker service using sliding-window string/token splitting
   - Convert each text chunk into a float array (vector) via an embedding API and store it with metadata.Call OpenAI/Azure OpenAI /embeddings endpoint; store vectors in memory (Dictionary / List)
   - Identify the user problem, desired outcomes, constraints, and acceptance criteria.
   - Ask focused clarifying questions when a decision would materially change the design or behavior.

2. **Write the specification**
   - Create or update `specs/<feature>/spec.md` before implementing a feature.
   - Document the problem, goals, non-goals, user-visible behavior, constraints, and testable acceptance criteria.
   - Keep the specification concise and avoid embedding implementation details unless they are required constraints.

3. **Plan the implementation**
   - Create or update `specs/<feature>/plan.md` with the proposed design, affected areas, data/API changes, and validation strategy.
   - Create or update `specs/<feature>/tasks.md` as a checklist of small implementation and verification steps.
   - Reuse the repository's existing patterns and minimize unrelated changes.
   - Present the spec and plan to the user and wait for approval before changing application code.

4. **Implement and verify**
   - Implement only work supported by the approved requirements and acceptance criteria.
   - Update the tasks checklist as work progresses.
   - Run the smallest relevant tests, build, or validation command; fix regressions caused by the change.
   - If implementation reveals a requirement gap, update the specification and plan before proceeding.

5. **Report**
   - Summarize the delivered behavior, the spec artifacts, and validation results.
   - Clearly identify any unmet acceptance criteria or checks that could not be run.

## Repository context

- This is an ASP.NET Core Web API targeting .NET 10.
- Preserve existing project conventions and avoid introducing dependencies unless the requirements need them.
- Do not claim a change is complete unless its acceptance criteria have been checked.
