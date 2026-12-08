using System.Globalization;
namespace Resources.Core;
// Small deterministic arithmetic language. No reflection, I/O, calls into runtime or scripts.
internal sealed class Formula
{
    private readonly string text; private int pos; private int depth; private readonly Func<double[],double> root;
    private static readonly string[] Names=["k","ci","cj","ri","rj","si","sj","ds","h","alpha","beta","dt"];
    public Formula(string text) { if(string.IsNullOrWhiteSpace(text)||text.Length>2048) throw new ArgumentException("Invalid formula length"); this.text=text; root=Expr(); Space(); if(pos!=text.Length) throw new ArgumentException($"Unexpected token at {pos}"); }
    public double Eval(double[] a)=>root(a);
    private void Space(){while(pos<text.Length&&char.IsWhiteSpace(text[pos]))pos++;}
    private bool Eat(char c){Space();if(pos<text.Length&&text[pos]==c){pos++;return true;}return false;}
    private Func<double[],double> Expr(){var a=Term();while(true){if(Eat('+')){var l=a;var r=Term();a=x=>l(x)+r(x);}else if(Eat('-')){var l=a;var r=Term();a=x=>l(x)-r(x);}else return a;}}
    private Func<double[],double> Term(){var a=Unary();while(true){if(Eat('*')){var l=a;var r=Unary();a=x=>l(x)*r(x);}else if(Eat('/')){var l=a;var r=Unary();a=x=>l(x)/r(x);}else return a;}}
    private Func<double[],double> Unary(){if(++depth>64)throw new ArgumentException("Formula too deep");try{if(Eat('-')){var a=Unary();return x=>-a(x);}if(Eat('+'))return Unary();var b=Atom();if(Eat('^')){var e=Unary();return x=>Math.Pow(b(x),e(x));}return b;}finally{depth--;}}
    private Func<double[],double> Atom(){Space();if(Eat('(')){var a=Expr();if(!Eat(')'))throw new ArgumentException("Expected )");return a;}
        int start=pos;if(pos<text.Length&&(char.IsDigit(text[pos])||text[pos]=='.')){while(pos<text.Length&&(char.IsDigit(text[pos])||text[pos]=='.'))pos++;if(pos<text.Length&&(text[pos]=='e'||text[pos]=='E')){pos++;if(pos<text.Length&&(text[pos]=='+'||text[pos]=='-'))pos++;while(pos<text.Length&&char.IsDigit(text[pos]))pos++;}double v=double.Parse(text[start..pos],CultureInfo.InvariantCulture);if(!double.IsFinite(v))throw new ArgumentException("Nonfinite literal");return _=>v;}
        while(pos<text.Length&&(char.IsLetterOrDigit(text[pos])||text[pos]=='_'))pos++;string name=text[start..pos];int idx=Array.IndexOf(Names,name);if(idx>=0)return x=>x[idx];if(!Eat('('))throw new ArgumentException($"Unknown variable {name}");var l=Expr();if(Eat(',')){var r=Expr();if(!Eat(')'))throw new ArgumentException("Expected )");return name switch {"pow"=>x=>Math.Pow(l(x),r(x)),"min"=>x=>Math.Min(l(x),r(x)),"max"=>x=>Math.Max(l(x),r(x)),_=>throw new ArgumentException($"Unknown function {name}")};}if(!Eat(')'))throw new ArgumentException("Expected )");return name switch {"abs"=>x=>Math.Abs(l(x)),"sqrt"=>x=>Math.Sqrt(l(x)),"exp"=>x=>Math.Exp(l(x)),"log"=>x=>Math.Log(l(x)),_=>throw new ArgumentException($"Unknown function {name}")};}
}
