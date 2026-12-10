# Leave: a workflow provider

*[العربية](README.ar.md)*

A small leave-request module that gives the workflow engine (the platform's Elsa module) events, an action and a default
workflow for the business domain `hr`. The engine needs no change to use them. It shows what the platform's *workflow
providers* contract asks of a module.

## Who approves

The workflow does not name a person or a role. Its **Ask user** step says *ask whoever may approve this record*
(**Approvers of this record**: `approve`), and the engine asks this module who that is:

- everyone who holds `leave.request.approve` on the request's department **now**: through a position, a shift they are
  checked in to, or a grant on that department. A grant for the whole tenant and platform roles do not count;
- never the requester, or whoever filed the request while acting as them, also not while acting as someone else;
- the requester may name one of them to be **told first**. The others may still answer, and the first answer wins;
- the engine asks again before it accepts an answer, so a removed permission stops counting at once. If nobody qualifies,
  the request waits.

**Everyone who qualifies sees the question's title and message**, so the workflow puts no dates or reasons in them.
This sample has one level, the department. A module with a tree of units lists the record's scopes nearest first, and may
also refuse one person's choice (a limit on the number of days, say); this one does neither.

It needs platform **1.0.0-preview.34** or later, and an `elsa` module that knows *Approvers of this record*
([Module.Elsa #27](https://github.com/soft-square-net/ModularBlazor.Module.Elsa/pull/27)). With an older engine the run
faults at **Ask user**.

## What it declares

| Item | Key | Notes |
| --- | --- | --- |
| Domain | `hr` | |
| Record | `request` | `leave:request:{id}`. Its area is the department it was filed in. |
| Start event | `submitted` | Payload: `version` (a whole number). |
| Signal | `withdrawn` | Payload: `version`. |
| Actions | `approve`, `reject` | Each needs a person's decision. Input: `note` (optional). `approve` also declares who may decide. Two actions, so that a workflow cannot record an approval for someone who answered "reject". |
| Default workflow | `leave-request`, version 2 | [`Workflows/leave-request.v2.json`](src/WebApi.Modules.Leave/Workflows/leave-request.v2.json): ask who may approve, then record the answer; a withdrawal ends the run. |

Each branch of the workflow ends in its own `Finish` step. The engine holds a step with several incoming connections
until all of them arrive, so one shared end would never run.

## Permissions

| Permission | Grant it | Lets the holder |
| --- | --- | --- |
| `leave.workflow.command` | to the HR workflow client only, in each tenant | confirm events and send commands |
| `leave.request.submit` | per department (`department:{key}`) | file requests there, and withdraw their own |
| `leave.request.approve` | per department | see that department's requests and decide them |

## How the module protects a request

- A notice published through the outbox proves nothing. The engine asks the module on the declared confirm route; the
  module stores the run's id before it answers and gives the same id when asked again.
- Every confirmation and command goes through the platform's guards (`WorkflowEventGuard`, `WorkflowCommandGuard`):
  the caller must be the domain's client and hold the command permission; the run, record and area must be the stored
  ones; the person who decided must hold the decision permission on the record's department. The module also refuses a
  version that has moved on.
- Only the domain's client asks who may approve (`WorkflowApproversGuard`), about the record of its own run. The answer
  grants nothing: it only narrows who counts among those who already hold the permission.
- Nobody decides their own leave: neither the requester nor whoever filed it while acting as them.
- A request withdrawn before any run starts nothing. A withdrawn or decided request takes no decision.
- `GET /api/leave/run-records/request/{id}/runs/{runId}` answers 204 only to someone who may see the request, and only
  for its own run.

## Routes (under `/api/leave`)

`POST /requests` (`department`, `from`, `to`, optional `approver` and `reason`), `GET /requests`, `GET /requests/{id}`,
`POST /requests/{id}/withdraw`, the run record check above, and the five `workflow/requests/{id}/...` routes the engine
calls. The sample has no user interface.

## Setting it up

1. Install it like any module: zip the build output of `src/WebApi.Modules.Leave` and upload it.
2. Host configuration, on the hosts that run the engine and those that run this module:
   `Workflows:Domains:hr:ClientId` and `:ClientSecret`, `Workflows:CatalogReader:ClientId` and `:ClientSecret`; on the
   hosts that serve the catalog, `Workflows:CatalogClients:0`. Register both clients in the identity service. Never
   commit a secret.
3. A platform operator lists the module in the `elsa` module's settings, `Elsa:Providers:hr = leave`, and restarts the
   hosts that run `elsa`. Until then the engine sends this module nothing, and drops the notices it published: a request
   filed before that does not start a run later.
4. In each tenant, an administrator grants the HR client `leave.workflow.command`, and grants people the two request
   permissions per department.
5. Optional, for run timelines: add `leave` to `Elsa:Timeline:RecordModules`. A host whose modules run in separate
   pools also needs `Runs:RecordCheckBaseUrl`.

Use a host that keeps module settings out of the host-only `Workflows:*` sections (Platform
[#96](https://github.com/soft-square-net/ModularBlazor.Platform/pull/96); the `1.0.0-preview.13` host does not).

**From version 1.0.0 of this sample:** the action `decide` and version 1 of the workflow are gone. That workflow could
not ask anyone, so a run it started waits or has faulted: cancel it and file the request again.

## Tests

```bash
dotnet test samples/Leave/tests/WebApi.Modules.Leave.Tests
```

The platform's command, event and approvers contract kits run over the module's real routes, with the module's own rules beside
them. The tests use SQLite and stand in for sign-in, grants and the outbox.
