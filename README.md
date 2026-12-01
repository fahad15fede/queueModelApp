# QueueLab — Queueing Calculator and Simulator

Modelling & Simulation project (BSCS 6th semester). A C# / ASP.NET Core API with a Blazor WebAssembly interface that:

- **calculates** queueing models with one or more servers: **M/M/c, M/G/c and G/G/c**;
- **simulates** a queue customer by customer, **with or without preemptive priority**;
- draws the **Gantt chart** and **graphs**: waiting time, inter-arrival / arrivals over time, turnaround, and queue length.

**Live:** https://fahad15fede.github.io/queueModelApp/

## Live version (GitHub Pages)

The whole app runs in the browser: `LocalApiHandler` answers the app's `api/...` requests with the same calculator and simulator code, so no server is needed. On every push to `main`, `.github/workflows/pages.yml` runs the tests, publishes the web app, and deploys it to GitHub Pages.

One-time setup (repository owner): **Settings → Pages → Build and deployment → Source: GitHub Actions**, then re-run the "Deploy to GitHub Pages" workflow (Actions tab).

## Run it

Windows Smart App Control blocks programs built on this PC, so the app is built and run inside Microsoft's .NET 10 SDK container. You need Docker Desktop with "Engine running".

```powershell
.\run.ps1             # start the app at http://localhost:5100 (Ctrl+C to stop)
.\run.ps1 -Detach     # start in the background; stop with: docker stop queuelab
.\test.ps1            # build and run all tests
```

The first start takes about a minute (it downloads NuGet packages into the `queuelab-nuget` volume). Without Smart App Control you can also use the .NET 10 SDK directly: `dotnet run --project QueueSimulator.Api -c Release`.

## Pages

| Page | What it does |
|---|---|
| **Calculator** (`/`) | Formula answers (ρ, P0, Pw, Lq, L, Wq, W) for M/M/c, M/G/c and G/G/c, with the working steps. |
| **Simulator** (`/simulator`) | Simulation table, Gantt chart, graphs, server utilization and results by priority. |
| **Formulas** (`/formulas`) | Every formula used. |

## Calculator

- **Servers c** from 1 to 100. Model pills: M/M/c, M/G/c, G/G/c, or **Auto**, which detects the model from the distributions you choose.
- **M** = Exponential; **G** = Uniform, Gamma or Normal.
- Each process is entered as a **mean time or a rate**, each with its own unit.
- **Uniform and Gamma:** "Given in the question" switches between **a and b** / **k and θ** (the mean is worked out and shown) and **Mean and spread** (mean or rate with σ, σ², Ca/Cs or k).
- Results can be shown in seconds, minutes or hours at any time.

| Model | Lq |
|---|---|
| M/M/1 (exact) | ρ² / (1 − ρ) |
| M/G/1 (exact, Pollaczek–Khinchine) | (ρ² + λ² Var(S)) / [2(1 − ρ)] |
| G/G/1 (approximation) | ρ²(1 + Cs²)(Ca² + ρ²Cs²) / [2(1 − ρ)(1 + ρ²Cs²)] |
| M/M/c (exact, Erlang C) | P0 · aᶜ ρ / [c!(1 − ρ)²], with P0 = 1 / [Σₙ₌₀^(c−1) aⁿ/n! + aᶜ / (c!(1 − ρ))] |
| M/G/c, G/G/c (Allen–Cunneen) | Lq(M/M/c) · (Ca² + Cs²) / 2 |

λ = 1/E[A], μ = 1/E[S], a = λ/μ, ρ = λ/(cμ), Wq = Lq/λ, W = Wq + 1/μ, L = λW. Results exist only when ρ < 1.

## Simulator

**Inputs are mean times, not rates.** For example λ = 2.65 min is the mean inter-arrival time and μ = 7.45 min the mean service time; the rate (1 ÷ mean) is shown under each input.

1. **Inter-arrival times**
   - **Poisson (table lookup):** P(x) = e^−λ λˣ / x!, cumulative probability, and Lookup (the cumulative shifted down one row). A Ran# in [Lookup, Cumulative) gives x. Rows continue until the cumulative probability reaches 0.9999.
   - **Exponential:** X = −μ · ln(R). **Uniform:** X = a + (b − a) · R. **Normal:** Box–Muller; negative values are drawn again. **Gamma:** X = −θ · ln(R₁ · … · Rₖ).
2. **Arrival times:** customer 1 arrives at 0; arrival = previous arrival + inter-arrival.
3. **Service times:** from the service distribution, with its own random numbers.
4. **Rounding:** times can be rounded to whole numbers.
5. **Servers:** one shared queue; when several servers are free, server 1 is used first.
6. **Table:** turnaround = end − arrival, wait = turnaround − service, response = first start − arrival, and server idle time, with Sum and Average rows and a CSV download.
7. **Utilization:** class = busy ÷ Σ service; standard = busy ÷ end time.

| Customers | |
|---|---|
| Poisson table | one per row of the lookup table |
| Until closing | arrivals keep coming until the closing time (60 minutes by default) |
| Fixed | a number you choose (1 to 1,000) |

**Random numbers:** Ran# (4-decimal numbers, new every run; **Run again** gives a new table) or the **LCG** xᵢ = (a·xᵢ₋₁ + b) mod m, R = xᵢ/m (standard constants, or a small m = 123, a = 5, b = 2). The same LCG seeds always give the same table.

### Preemptive priority

- **Priority: None / Preemptive.** Priority 1 is the highest.
- **Random:** each customer takes one more Ran#, and the row of the priority table it falls in is its priority (2 to 5 levels; presets Equal and Few urgent).
- **Given:** type the priorities in customer order.
- When every server is busy, a higher-priority arrival stops the lowest-priority customer (the latest arrival among equals). That customer goes back to the queue and later finishes only its **remaining** service. Equal priorities are first come, first served.

### Gantt chart and graphs

- **Gantt chart:** one row per server, a box per piece of service, and the times underneath. Idle time is hatched, priority colours are used, and an orange edge marks where a customer was preempted.
- **Graphs** (hover a column or line for the values):
  - waiting time per customer;
  - inter-arrival time per customer, or arrivals over time;
  - turnaround time per customer (waiting + service);
  - queue length over time.

## Input checks

Each invalid input gets a plain message, and nothing is calculated from it.

| Input | Allowed |
|---|---|
| Servers c | 1–100 (calculator), 1–20 (simulator) |
| Customers (fixed) | 1–1,000 |
| Closing time | above 0, at most 100,000 |
| Mean, b, σ, θ (simulator) | above 0, at most 1,000,000 |
| Poisson λ | above 0, at most 100 |
| Uniform | 0 ≤ a < b |
| Gamma k (simulator) | whole number 1–50 |
| Priority probabilities | 0–1 each, adding up to 1 |
| Given priorities | whole numbers 1–9, one per customer |
| LCG | 2 ≤ m ≤ 2³¹, 1 ≤ a < m, 0 ≤ b < m, 0 ≤ seed < m |

## Projects

- **Contracts:** request and response records and enums.
- **Core:**
  - `ParameterResolver` and `ConfigurationValidator`: derive missing values and check the rules.
  - `QueueCalculator`: the formulas.
  - `Simulation/`:
    - `LcgGenerator`, `VariateGenerator`, `PoissonTable`, `PriorityTable`: random numbers, random times and priorities.
    - `SimulationEngine`: the event loop.
    - `TheoryComparer`: compares a simulation with the formulas. It is not shown in the app.
- **Api:** `/health`, `/api/options`, `/api/resolve`, `/api/calculate`, `/api/simulate`.
- **Web:** Blazor pages (`Calculator`, `Simulator`, `FormulaGuide`), `LocalApiHandler` (runs the calculations in the browser) and components (`GanttChart`, `ColumnChart`, `StepChart`, `ProcessInputForm`, `SimProcessCard`, …).
- **Tests (xUnit):** formulas, resolution, hand-solved simulation tables, LCG, priority cases, charts, edge cases, the API and UI state.
