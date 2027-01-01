using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

partial class Pop
{
    const string Brand = "Poptart's Popups";
    const string PayPal = "https://paypal.me/DonutMeow";
#if TEST
    const string Display = Brand + " Test 731";
#else
    const string Display = Brand;
#endif
    void AddSupport(Panel header)
    {
        var donate = new Button {
            Text="Donate", AccessibleName="Optional donation via PayPal",
            Font=new Font("Segoe UI",10,FontStyle.Bold), ForeColor=Color.White,
            BackColor=Color.FromArgb(59,56,98), FlatStyle=FlatStyle.Flat,
            Cursor=Cursors.Hand, Bounds=new Rectangle(373,31,88,36)
        };
        donate.FlatAppearance.BorderColor=Color.FromArgb(155,142,234);
        donate.FlatAppearance.MouseOverBackColor=Purple;
        donate.Click+=(s,e)=>{using(var panel=SupportDialog())panel.ShowDialog(this);};
        header.Controls.Add(donate);
    }
    Form SupportDialog()
    {
        var form=new Form {
            Text=Brand, Icon=Icon, BackColor=Color.White, ForeColor=Ink,
            StartPosition=FormStartPosition.CenterParent, ShowInTaskbar=false,
            MaximizeBox=false, MinimizeBox=false, FormBorderStyle=FormBorderStyle.FixedDialog,
            ClientSize=new Size(392,445)
        };
        var title=new Label {Text="Support "+Brand,Font=new Font("Segoe UI",15,FontStyle.Bold),
            TextAlign=ContentAlignment.MiddleCenter,Bounds=new Rectangle(0,15,392,42)};
        var intro=new Label {Text="Every feature is free. If you’d like to chip in, scan the code or use the PayPal link below.",
            TextAlign=ContentAlignment.MiddleCenter,Font=new Font("Segoe UI",10),ForeColor=Muted,Bounds=new Rectangle(26,60,340,55)};
        var qr=new PictureBox {Bounds=new Rectangle(97,118,198,198), SizeMode=PictureBoxSizeMode.Zoom,
            AccessibleName="Donation QR code for paypal.me/DonutMeow"};
        using(var resource=typeof(Pop).Assembly.GetManifestResourceStream("donation.png"))
        using(var image=Image.FromStream(resource)) qr.Image=new Bitmap(image);
        form.Disposed+=(s,e)=>qr.Image.Dispose();
        var link=new LinkLabel {Text=PayPal.Substring(8),LinkColor=Purple,ActiveLinkColor=Ink,
            Font=new Font("Segoe UI",11,FontStyle.Bold),TextAlign=ContentAlignment.MiddleCenter,Bounds=new Rectangle(0,318,392,37)};
        link.LinkClicked+=(s,e)=>{
            try {Process.Start(new ProcessStartInfo(PayPal){UseShellExecute=true});}
            catch(Exception ex){Error(ex);}
        };
        var close=new Button {Text="Close",DialogResult=DialogResult.Cancel,FlatStyle=FlatStyle.Flat,BackColor=Purple,
            ForeColor=Color.White,Font=new Font("Segoe UI",10,FontStyle.Bold),Bounds=new Rectangle(116,378,160,42)};
        close.FlatAppearance.BorderSize=0;
        form.Controls.AddRange(new Control[]{title,intro,qr,link,close});
        form.CancelButton=close;form.ActiveControl=close;
        form.AutoScaleDimensions=new SizeF(96,96);form.AutoScaleMode=AutoScaleMode.Dpi;
        return form;
    }
}
