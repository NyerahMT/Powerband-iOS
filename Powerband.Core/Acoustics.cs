using System;

namespace Powerband {
// Stereo early arrivals plus a feedback delay network. Paths are in samples at 48 kHz.
// The feedback matrix is orthogonal, with frequency-dependent loss on every return.
sealed class DynoRoom {
    readonly double[] early=new double[4096],a=new double[2048],b=new double[2048],c=new double[4096],d=new double[4096];
    readonly double[] leftWall=new double[8192],rightWall=new double[8192];
    int n;
    public double Decay=.58;
    double feedback=.346;
    double la,lb,lc,ld,lp,wall,wet;
    public void Mix(double feed,double amount,out double left,out double right){
        feedback+=.00036*(.204+.245*Decay-feedback);
        wet+=.002*(amount-wet);
        int k=n&4095;
        lp+=.32*(feed-lp);
        early[k]=lp;
        double l=early[(n-317)&4095]*.37+early[(n-743)&4095]*.30-early[(n-1249)&4095]*.23+early[(n-2039)&4095]*.18;
        double r=early[(n-461)&4095]*.32+early[(n-631)&4095]*.28-early[(n-1601)&4095]*.22+early[(n-1907)&4095]*.21;
        la+=.42*(a[(n-1493)&2047]-la);
        lb+=.36*(b[(n-1879)&2047]-lb);
        lc+=.45*(c[(n-2309)&4095]-lc);
        ld+=.39*(d[(n-2797)&4095]-ld);
        wall+=.009*(lp-wall);
        double input=lp-.76*wall;
        a[n&2047]=input+feedback*(la+lb+lc+ld);
        b[n&2047]=-.9*input+feedback*(la-lb+lc-ld);
        c[k]=.84*input+feedback*(la+lb-lc-ld);
        d[k]=-.81*input+feedback*(la-lb-lc+ld);
        // Diffuse the far returns through unequal all-pass sections. No dry
        // signal here, so a close mic can fade the entire room out smoothly.
        double fl=lb+lc-ld,fr=la-lb+lc;
        double al=leftWall[(n-3539)&8191]-.54*fl,ar=rightWall[(n-4163)&8191]-.54*fr;
        leftWall[n]=fl+.54*al;rightWall[n]=fr+.54*ar;
        left=wet*(l+.16*fl+.182*al+.09*early[(n-2999)&4095]);
        right=wet*(r+.16*fr+.182*ar+.09*early[(n-3437)&4095]);
        n=(n+1)&8191;
    }
}
}
