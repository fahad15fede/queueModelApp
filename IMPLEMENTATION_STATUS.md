# Current implementation status

## Latest change: theory-only calculator

- Simulation removed completely: random sampler, event engine, `/api/simulate`, simulation settings, histogram, customer table, theory-vs-simulation comparison and the customers CSV.
- Poisson added as a distribution ("M"), equivalent to Exponential for the formulas.
- Distribution choices widened: M/M/1 = Poisson/Exponential for both; M/G/1 = Poisson/Exponential arrivals + any service; G/G/1 and Distributions mode = any + any.
- Times shown in seconds, minutes and hours everywhere: under every input, in the resolved values, in result cards, in a results table, and in the Working tab. A unit switch in the results header works after calculating without recalculating.
- Mean/rate choice is per process: arrival and service each have their own "Enter mean time / Enter rate" toggle (the old global selector was removed).
- Page renamed to /calculator (/simulator still works).
- ASP.NET packages bumped from 10.0.0 to 10.0.14 because NuGet audit reports high-severity advisories for 10.0.0 (the build treats warnings as errors).

## Verification

88 automated tests pass in Release. The app was started and smoke-tested over HTTP (health, page, M/G/1 calculation, simulate endpoint gone). Browser visual check still pending.
