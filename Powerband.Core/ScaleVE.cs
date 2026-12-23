namespace Powerband {
public partial class Tune {
    public void ScaleVE(Tune reference){
        for(int j=0;j<10;j++)for(int i=0;i<17;i++){
            double p=Rows(0)[j];
            Set(0,i,j,reference.Get(0,i,j)*TrueVE(i,p)/reference.TrueVE(i,p));
        }
    }
}
}

