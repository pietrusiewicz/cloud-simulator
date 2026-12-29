# Simulation projects

See the [2.2 Windows guide](WINDOWS-2.2.md) for the designer, cost comparison, terminal, local VM links and load tests.

For 1.5 operations and changed costs see the [service guide](SERVICES.md).

Choose Lab and open the top-left menu. Select Simulation. Type a project name such as Testing and click **Open / new**. Projects have separate resources, simulated clocks and bills. Development opens on startup of the simulation view. The global compartment and region selectors apply to the separate local VM tools.

## Run a scenario
 
Import [Production](examples/production.lab) for 100 servers plus six supporting resources or [Recovery](examples/recovery.lab) to inspect a simulated database restore. Use separate empty projects.

Choose **Project plan → Example → Apply** in an empty project. Apply replaces the entire simulated history. Export the current plan beforehand to preserve a copy. Import loads a draft. Apply validates and replays the draft locally from hour zero. No shell, SQL or guest code runs.

Use the command field under the inventory to run one line at a time. Open **Billing and events** to see outcomes.

```text
probe app.test
stop web-2
probe app.test
ping web-1 db
unroute 1 2
ping web-1 db
route 1 2
write db second
fail Paris
probe resize
restore db Warsaw
recover Paris
probe resize
tick 730
```

The balancer rotates through healthy pool members. Removing the outbound route prevents a round trip. Probes check service availability independently of the subnet path. The example snapshot predates the write, so restoring the database in Warsaw returns its value to first. The function in Paris can run again only after recovery.

## Capacity and costs

**Create pool** shows a rate before creating resources. Each pool uses one simulated /24 with addresses 10.0.SUBNET.HOST. Choose distinct addresses across the project. Set count to 100 and first IP to 1 to create 100 resources without provisioning VM disks. Select multiple rows for batch operations. Project limits are 1,000 resources, 3,000 lines and 256 KB. For a long history, export and start a fresh project.

Time advances only with tick or the clock buttons. The bill uses fictional credits, not provider prices. Each running replica costs 0.01 per vCPU and 0.002 per GiB of RAM per hour. Disk costs 0.0001 per GiB per hour and one replaceable snapshot costs 0.00005 per GiB per hour even during outages. Functions use 0.0002 per successful invocation instead of hourly compute. Only explicit transfer commands accrue traffic costs at 0.02 per GiB. Forecasts assume 730 hours of unchanged allocations. A project budget is advisory and cumulative. Set budget 0 to disable it.

## Scope

- The plan is an ordered command log. Use the command reference under Project plan. It is not a Terraform or Kubernetes file. Project files and the previous save live under %LOCALAPPDATA%\\CloudSimulator\\Simulations. Exported files contain the full history, including removed records. Keep credentials and sensitive data out of them.
- Use as alex in the example to try the operator role. Operators can start and stop resources, change load, advance time and record transfers. Viewers can inspect and test connectivity. Use as owner to return. Roles illustrate policy effects inside the simulation. Anyone with local file access can edit a plan.
- CPU load is supplied manually. A load command recalculates replica count at a target of 60 percent within scale limits. Deployments can schedule replicas on simulated workers. Container images and database engines are labels. Databases store named values. Functions record invocations and can consume simulated queue messages. There is no live cluster, SQL server or function runtime.
- Public IPs use documentation addresses. DNS, routing, region failures and recovery are local state changes. Restore moves a resource and recovers its saved database value. It does not recreate a removed resource. No real network settings or QEMU guests are changed.
