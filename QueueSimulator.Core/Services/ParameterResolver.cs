using QueueSimulator.Contracts;
namespace QueueSimulator.Core;
public sealed class ParameterResolver
{
 private static string FieldName(string key)=>key switch
 {
  "mean"=>"the mean time","rate"=>"the rate","variance"=>"the variance σ²","sd"=>"the standard deviation σ",
  "cv"=>"the coefficient of variation","cv2"=>"the squared coefficient of variation","min"=>"minimum a","max"=>"maximum b",
  "shape"=>"shape k","scale"=>"scale θ",_=>key
 };
 public static bool Close(double a,double b)=>Math.Abs(a-b)<=1e-14+1e-8*Math.Max(Math.Abs(a),Math.Abs(b));
 public ResolvedProcess Resolve(ProcessInputDto p,string path,List<ValidationIssueDto> issues)
 {
  var d=new Dictionary<string,double>();var steps=new List<DerivationStep>();var errors=new HashSet<string>();
  void Error(string key,string message){if(errors.Add(key+message))issues.Add(new(path+"."+key,message));}
  string Display(string key,double value)
  {
   var quantity=key switch{"mean"=>p.Mean,"rate"=>p.Rate,"variance"=>p.Variance,"sd"=>p.StandardDeviation,"min"=>p.Minimum,"max"=>p.Maximum,"scale"=>p.Scale,_=>null};
   if(quantity is null||!Enum.IsDefined(quantity.Unit))return $"{value:G10} (canonical units)";
   var power=key=="variance"?2:key=="rate"?-1:1;var converted=UnitConverter.Display(value,quantity.Unit,power);
   var unit=power==2?$"{quantity.Unit}²":power==-1?$"customers/{quantity.Unit}":quantity.Unit.ToString();return $"{converted:G10} {unit}";
  }
  void Put(string key,double value,string formula,bool supplied=false)
  {
   if(!double.IsFinite(value)){Error(key,"Value must be finite; input or derivation exceeds the numerical range.");return;}
   if(d.TryGetValue(key,out var old)){if(!Close(old,value))Error(key,$"Conflict: {formula.Replace("CV",path=="arrival"?"Ca":"Cs")} implies {Display(key,value)}; entered/resolved value is {Display(key,old)}.");return;}
   d[key]=value;steps.Add(new(path+"."+key,formula,value,supplied));
  }
  void Q(string key,QuantityInputDto? q,int power=1){if(q is null)return;if(!Enum.IsDefined(q.Unit)){Error(key,"Unknown unit.");return;}Put(key,UnitConverter.Normalize(q,power),"supplied → canonical seconds",true);}
  Q("mean",p.Mean);Q("rate",p.Rate,-1);Q("variance",p.Variance,2);Q("sd",p.StandardDeviation);Q("min",p.Minimum);Q("max",p.Maximum);Q("scale",p.Scale);
  if(p.Cv.HasValue)Put("cv",p.Cv.Value,"supplied",true);if(p.CvSquared.HasValue)Put("cv2",p.CvSquared.Value,"supplied",true);if(p.Shape.HasValue)Put("shape",p.Shape.Value,"supplied",true);
  if(!Enum.IsDefined(p.Distribution))Error("distribution","Unknown distribution.");
  if(p.Distribution!=DistributionKind.Uniform&&(p.Minimum!=null||p.Maximum!=null))Error("distribution","Bounds are only valid for Uniform.");
  if(p.Distribution!=DistributionKind.Gamma&&(p.Shape!=null||p.Scale!=null))Error("distribution","Shape/scale are only valid for Gamma.");
  bool Has(string key)=>d.ContainsKey(key);double V(string key)=>d[key];
  void Rule(string dest,string formula,Func<double> derive,params string[] needs){if(needs.All(Has))Put(dest,derive(),formula);}
  // a ≥ b is simply wrong input: say so once, instead of deriving a mean from it and reporting the contradictions that follow.
  var badBounds=p.Distribution==DistributionKind.Uniform&&Has("min")&&Has("max")&&V("min")>=V("max");
  for(var i=0;i<12&&!badBounds;i++)
  {
   var count=d.Count;
   if(Has("mean")&&V("mean")>0)Rule("rate","rate = 1/mean",()=>1/V("mean"),"mean");
   if(Has("rate")&&V("rate")>0)Rule("mean","mean = 1/rate",()=>1/V("rate"),"rate");
   Rule("variance","variance = SD²",()=>V("sd")*V("sd"),"sd");
   if(Has("variance")&&V("variance")>=0)Rule("sd","SD = √variance",()=>Math.Sqrt(V("variance")),"variance");
   Rule("cv2","CV² = CV × CV",()=>V("cv")*V("cv"),"cv");
   if(Has("cv2")&&V("cv2")>=0)Rule("cv","CV = √CV²",()=>Math.Sqrt(V("cv2")),"cv2");
   if(Has("mean")&&V("mean")>0){
    Rule("cv","CV = SD/mean",()=>V("sd")/V("mean"),"sd","mean");
    Rule("cv2","CV² = variance/mean²",()=>V("variance")/V("mean")/V("mean"),"variance","mean");
    Rule("sd","SD = CV × mean",()=>V("cv")*V("mean"),"cv","mean");
    Rule("variance","variance = CV² × mean²",()=>V("cv2")*V("mean")*V("mean"),"cv2","mean");}
   if(Has("cv")&&V("cv")>0)Rule("mean","mean = SD/CV",()=>V("sd")/V("cv"),"sd","cv");
   if(Has("cv2")&&V("cv2")>0)Rule("mean","mean = √(variance/CV²)",()=>Math.Sqrt(V("variance")/V("cv2")),"variance","cv2");
   switch(p.Distribution)
   {
    case DistributionKind.Exponential:
    case DistributionKind.Poisson:
     // A Poisson process with rate r has Exponential gaps with mean 1/r, so CV = 1 and SD = mean.
     var name=p.Distribution==DistributionKind.Poisson?"Poisson process (Exponential gaps)":"Exponential";
     Put("cv",1,$"{name} CV = 1");Put("cv2",1,$"{name} CV² = 1");
     Rule("sd",$"{name} SD = mean",()=>V("mean"),"mean");Rule("mean",$"{name} mean = SD",()=>V("sd"),"sd");break;
    case DistributionKind.Deterministic:
     foreach(var key in new[]{"variance","sd","cv","cv2"})Put(key,0,"Deterministic spread = 0");break;
    case DistributionKind.Uniform:
     Rule("mean","Uniform mean = (a+b)/2",()=>V("min")/2+V("max")/2,"min","max");
     Rule("variance","Uniform variance = (b-a)²/12",()=>Math.Pow(V("max")-V("min"),2)/12,"min","max");
     Rule("min","a = mean − √(3 variance)",()=>V("mean")-Math.Sqrt(3*V("variance")),"mean","variance");
     Rule("max","b = mean + √(3 variance)",()=>V("mean")+Math.Sqrt(3*V("variance")),"mean","variance");
     Rule("max","b = 2 mean − a",()=>2*V("mean")-V("min"),"mean","min");
     Rule("min","a = 2 mean − b",()=>2*V("mean")-V("max"),"mean","max");
     Rule("max","b = a + √(12 variance)",()=>V("min")+Math.Sqrt(12*V("variance")),"min","variance");
     Rule("min","a = b − √(12 variance)",()=>V("max")-Math.Sqrt(12*V("variance")),"max","variance");break;
    case DistributionKind.Gamma:
     if(Has("shape")&&V("shape")>0)Rule("cv2","Gamma CV² = 1/k",()=>1/V("shape"),"shape");
     if(Has("cv2")&&V("cv2")>0)Rule("shape","Gamma k = 1/CV²",()=>1/V("cv2"),"cv2");
     Rule("mean","Gamma mean = kθ",()=>V("shape")*V("scale"),"shape","scale");
     Rule("variance","Gamma variance = kθ²",()=>V("shape")*V("scale")*V("scale"),"shape","scale");
     if(Has("mean")&&V("mean")>0)Rule("scale","Gamma θ = variance/mean",()=>V("variance")/V("mean"),"variance","mean");
     if(Has("shape")&&V("shape")>0){Rule("scale","Gamma θ = mean/k",()=>V("mean")/V("shape"),"mean","shape");Rule("scale","Gamma θ = √(variance/k)",()=>Math.Sqrt(V("variance")/V("shape")),"variance","shape");}
     if(Has("scale")&&V("scale")>0){Rule("shape","Gamma k = mean/θ",()=>V("mean")/V("scale"),"mean","scale");Rule("shape","Gamma k = variance/θ²",()=>V("variance")/V("scale")/V("scale"),"variance","scale");}break;
   }
   if(d.Count==count)break;
  }
  // Plain words: which value, and what it must be (times, rates, k and θ must be above 0; spreads and a may be 0).
  foreach(var pair in d)
  {
   var positive=pair.Key is "mean" or "rate" or "shape" or "scale";
   if(pair.Value<0||positive&&pair.Value==0)
    Error(pair.Key,$"{(path=="arrival"?"Arrivals":"Service")}: {FieldName(pair.Key)} must be {(positive?"greater than 0":"0 or more")}.");
  }
  if(p.Distribution==DistributionKind.Uniform&&Has("min")&&Has("max")&&V("min")>=V("max"))Error("min",$"{(path=="arrival"?"Arrivals":"Service")}: minimum a must be less than maximum b.");
  if(p.Distribution==DistributionKind.Gamma&&Has("variance")&&V("variance")==0)Error("variance","Gamma requires positive variance; use Deterministic instead.");
  if(p.Distribution==DistributionKind.Normal&&Has("variance")&&V("variance")<=0)Error("variance","Normal requires a positive standard deviation (σ).");
  double? Get(string k)=>d.TryGetValue(k,out var x)?x:null;
  return new(p.Distribution,Get("mean"),Get("rate"),Get("variance"),Get("sd"),Get("cv"),Get("cv2"),Get("min"),Get("max"),Get("shape"),Get("scale"),steps);
 }
}
