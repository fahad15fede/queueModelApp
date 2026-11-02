namespace QueueSimulator.Contracts;
public enum QueueModel { MM1, MG1, GG1 }
// Poisson = a Poisson arrival/service process: counts per time unit are Poisson, so the times
// between events are Exponential. For queue theory it behaves exactly like Exponential ("M").
public enum DistributionKind { Exponential, Uniform, Gamma, Deterministic, Moments, Normal, Poisson }
public enum TimeUnit { Second, Minute, Hour }
public enum SetupMode { ModelWise, DistributionWise }
