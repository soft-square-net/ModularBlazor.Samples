# Leave: a workflow provider

*[العربية](README.ar.md)*

A small leave-request module that gives the workflow engine (the platform's Elsa module) events, an action and a default
workflow for the business domain `hr`. The engine needs no change to use them. It shows what the platform's *workflow
providers* contract asks of a module.

> **Known gap: the default workflow cannot ask anyone yet.** It names the approver with
> `{"type": "Input", "value": "approver"}`, meaning the `approver` of the confirmed start. The engine (Elsa 3.9.0) drops
> the `value` of such an expression when it reads a workflow from JSON, so the **Ask user** step has no person and the
> run faults there. We found no other way for a workflow to read a start's payload. Fixing it needs a change in the
> engine.

## What it declares

| Item | Key | Notes |
| --- | --- | --- |
| Domain | `hr` | |
| Record | `request` | `leave:request:{id}`. Its area is the department it was filed in. |
| Start event | `submitted` | Payload: `approver` (a user id) and `version` (a whole number). |
| Signal | `withdrawn` | Payload: `version`. |
| Action | `decide` | Needs a person's decision. Input: `result` (`approved` or `rejected`), `note`. |
| Default workflow | `leave-request` | [`Workflows/leave-request.v1.json`](src/WebApi.Modules.Leave/Workflows/leave-request.v1.json): ask, then record the answer; a withdrawal ends the run. |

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
- Nobody decides their own leave: neither the requester nor whoever filed it while acting as them.
- A request withdrawn before any run starts nothing. A withdrawn or decided request takes no decision.
- `GET /api/leave/run-records/request/{id}/runs/{runId}` answers 204 only to someone who may see the request, and only
  for its own run.

## Routes (under `/api/leave`)

`POST /requests` (`department`, `approver`, `from`, `to`, `reason`), `GET /requests`, `GET /requests/{id}`,
`POST /requests/{id}/withdraw`, the run record check above, and the three `workflow/requests/{id}/...` routes the engine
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

## Tests

```bash
dotnet test samples/Leave/tests/WebApi.Modules.Leave.Tests
```

The platform's command and event contract kits run over the module's real routes, with the module's own rules beside
them. The tests use SQLite and stand in for sign-in, grants and the outbox.
