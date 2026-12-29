# Personal cloud simulation · Windows 1.5

See the [2.2 Windows guide](WINDOWS-2.2.md) for the designer, cost comparison, terminal, local VM links and load tests.

## First run

1. Open Lab. In the top-left menu select Simulation. Enter a new project name, for example ParisRecovery, and select Open / new. Confirm the project name above the table.
2. Open Project plan and select Regional failover example. Preview shows the effect on resources, clock, rate, bill and desired state. Apply saves the entire draft. To check the final state immediately, import [failover.lab](examples/failover.lab) instead.
3. Open Services. Choose an area, an operation and its inputs. Preview runs the same calculation in memory. Apply saves it. Syntax displays the corresponding plan command. Values are case sensitive and use single tokens.
4. Choose Recovery → Region outage → Warsaw. Apply, then select Advance clock and enter 3. Apply again. The clock moves from h12 to h15. The primary is fenced at h14. The replica receives the DNS record. Recovering Warsaw leaves the former primary offline to avoid a second writer.
5. For a second run use a separate project. Turn the VPN link between 1 and 2 down, write a new value to east, then advance four hours before failing Warsaw. This time one unreplicated write is lost. Compare the events and the row for the promoted database.

## What the simulator models

| Area | Controls and effects |
|---|---|
| Access | Group roles, scoped overrides, user selection and secret version binding. Exact targets take precedence over all, then the group role applies. Inherit removes an override. A rotated secret makes bound instances unhealthy until rebound. Enter an identifier only. |
| Network | Both directed routes must exist between distinct subnets. A configured tunnel must also be up. DNS resolves to a resource or a round-robin pool. Fallback handles an unhealthy origin. WAF checks an exact path token before cache lookup. TTL uses simulated hours. Set TTL to zero to flush and disable caching. |
| Data | Set record writes a named value. Write database updates the default record. Replication copies the records when both ends are healthy and connected. Snapshots store one replaceable copy. Object rollback appends a copy of the requested version. |
| Workloads | Schedule pods places deployment or container replicas by worker name, subject to VM pool, region, CPU and RAM. Host failure reschedules what fits. Each rollout keeps one previous image. A function processes a queue message on demand. After three failed attempts use Retry dead letter, then Process next. |
| Automation | Declare state stores desired CPU, RAM, copies and power on an existing resource. Review drift and reconcile a single target or all. Use an interval of zero to disable scheduled snapshots. CPU targets affect the next manually supplied load sample within the scaling bounds. |
| Observability | Check alerts, running replicas, CPU input and samples recorded after clock advances. CPU percentages are scenario inputs. The project metric is the mean across powered resources in available regions. |
| Costs | Compare hourly forecast and cumulative credits by resource. Charges already accrued for removed names remain in the ledger. Reusing the same name groups charges. A budget triggers an advisory event on crossing. |
| Recovery | Configure replication first, then select a primary and a standby in different regions. Set promotion delay and maximum acceptable outage and data gap in hours. When the primary fails, a healthy standby takes over after the delay. Recovery before the delay cancels promotion. |

## Model boundaries

All services are local state machines. No provider API, live VPN, real DNS, cluster control plane, SQL server or function code is involved. Ping checks subnet routes. Probe and HTTP assess service availability without a client subnet. The path rule is an exact match. Use local VM tools separately to boot Linux guests.

Roles apply to simulated commands. Anyone with local file access can change identity or edit history. Secret identifiers contain version numbers only. Never include real credentials, keys, personal information or other sensitive values. The exported text contains prior operations even after simulated removal.

Snapshots and replication copy simulated database records. Restoring simulated disks does not change files on the PC. The data gap is the interval from last successful synchronization to the outage when a version is missing. Lost writes count the difference in generations. Promotion switches direct DNS records. There is no automatic failback.

## Files and costs

Plans are replayed from hour zero. Export before editing. Previous save loads the most recent backup as a draft. Apply replaces the active plan. Keep exports outside the live Simulations folder. The 1.5 build also enforces a simulation work limit on scheduling and time steps. If reached, shorten the plan or divide the experiment into separate projects.

Rates are fictional. The [base rates](SIMULATION.md#capacity-and-costs) still apply. Scheduled workloads use host CPU and RAM in place of separate compute charges. Additional hourly credits are 0.005 per load balancer, 0.01 per active tunnel, 0.001 per bucket and 0.0001 per stored object version. The forecast holds current capacity constant. Replaying a 0.8 plan with a load balancer recalculates past costs using the new rates. The older app cannot open plans containing new commands.

## Verification

The source includes PlatformTests.cs, the manager integration tests and scenario-test.sh. They cover the milestone cases listed in [the roadmap](ROADMAP.md), including two original plans run through both engines. Manual Windows checks still include setup, launch from a shortcut, display scaling, update on exit and uninstall with retained project files.
