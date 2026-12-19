namespace Galtrader.Core;

/// <summary>Port of pname.bas (N. Utzig) - random planet name generation.</summary>
public static class PlanetNameGenerator
{
    private static readonly string[] Prefixes = (
        "alpha,beta,gamma,omega,tri,duo,spectra,bina,hydra,cano," +
        "expo,mega,do,ma,bi,qua,pen,load,test,mono," +
        "ursa,cepha,leo,aqua,tau,span,neo,sex,dra,dil," +
        "poly,ban,ben,pre,excel,homo,tel,fru,micro,mini," +
        "sim,cim,cut,cru,ja,ki,lar,bung,ever,god," +
        "wonder,water,necro,win,sun,sola,luna,stella,o,i," +
        "zo,zone,plane,top,out,off,in,other,xeno,thar," +
        "bo,no,oni,uni,doo,boo,snea,tar,dia,yu," +
        "en,eg,my,hol,jar,kli,kro,mole,pi,ro," +
        "xero,ya,in,ib,cy,zy,by,rhino,anti,omni," +
        "gli,cla,pro,re,spu,ana,fun,fore,ga,go," +
        "pha,pho,terra,vo,vul,snow,blood,mar,ven,mer," +
        "gore,aa,ee,ii,oo,uu,gna,who,bur,sala," +
        "reci,reta,pyro,ultra,bul,ir,hemo,co,hyper,meso," +
        "emi,dark,slave,narco,fighter,last,first,second,third,mid," +
        "main,dog,cat,fish,sky,hunter,pitt,crown,king,queen," +
        "flex,cor,proto,pola,equi,lata,longi,ad,at,ith").Split(',');

    private static readonly string[] Suffixes = (
        "con,lex,ni,peia,ces,cron,gus,tax,nor,ceros," +
        "ris,sus,sos,sis,can,goid,star,num,nus,bis," +
        "culum,culus,dar,dis,dun,don,dill,den,fu,fus," +
        "vid,vun,xor,xon,zian,sian,scior,xior,sion,tion," +
        "pus,-world,land,go,axx,star,a,i,o,y," +
        "hole,pit,put,dud,du,pu,ono,unu,nu,home," +
        "center,-one,ex,ox,ix,mania,manx,end,cross,jun," +
        "ov,s,x,dolar,nius,as,less,bie,ker,di," +
        "to,utu,ufi,obi,ab,ble,ree,some,pe,it," +
        "shi,l,ne,le,re,ap,tron,eki,ki,cho," +
        "gr,ikh,okka,zoa,era,na,th,ch,sh,tch," +
        "angulum,rrus,alis,lios,line,tech,lf,stock,bar,bone," +
        "mander,pori,c,k,nk,full,ot,rt,gle,glo," +
        "vis,vane,ac,ack,new,dee,-planet,jip,gen,gan," +
        "dock,port,-landing,harbor,bay,cove,-island,field,city,town," +
        "vus,ibod,inor,ivin,haven,nest,pot,ng,gh,tk").Split(',');

    private const int StLimit = 170;   // prefix data limit
    private const int EnLimit = 160;   // suffix data limit

    public static string Generate(Random rnd) => Generate(rnd, "");

    private static string Generate(Random rnd, string ptype)
    {
        for (int attempt = 0; attempt < 1000; attempt++)
        {
            string d1 = Prefixes[(int)(StLimit * rnd.NextDouble())];
            string d4 = "";
            if (rnd.NextDouble() < .05)            // 5% chance of a second prefix
                d4 = Prefixes[(int)(StLimit * rnd.NextDouble())];
            string d2 = Suffixes[(int)(EnLimit * rnd.NextDouble())];
            if (ptype != "one" && rnd.NextDouble() < .05)   // 5% chance of hyphenated double name
                d2 = d2 + "-" + Generate(rnd, "one");
            string d0 = d1 + d4 + d2 + " ";
            if (d0.Length > 10) continue;          // names larger than this are thrown out
            return d0.Trim();
        }
        return "ALPHACON";
    }
}
