import com.google.zxing.*;
import com.google.zxing.common.*;
import com.google.zxing.qrcode.*;
import java.awt.image.BufferedImage;
import javax.imageio.ImageIO;
import java.io.File;
class DonationQr {
 public static void main(String[] args)throws Exception{
  String url="https://paypal.me/DonutMeow";
  if(args.length==0){
   var bits=new QRCodeWriter().encode(url,BarcodeFormat.QR_CODE,198,198);
   var img=new BufferedImage(198,198,BufferedImage.TYPE_INT_RGB);
   for(int y=0;y<198;y++)for(int x=0;x<198;x++)img.setRGB(x,y,bits.get(x,y)?0:0xffffff);
   ImageIO.write(img,"png",new File("donation.png"));
  }
  var img=ImageIO.read(new File(args.length==0?"donation.png":args[0]));
  int w=img.getWidth(),h=img.getHeight();
  var pixels=new RGBLuminanceSource(w,h,img.getRGB(0,0,w,h,null,0,w));
  var result=new QRCodeReader().decode(new BinaryBitmap(new HybridBinarizer(pixels)));
  if(!url.equals(result.getText()))throw new Exception("Unexpected destination");
  System.out.println(result.getText());
 }
}
