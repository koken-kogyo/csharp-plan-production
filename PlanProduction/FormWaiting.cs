using System;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PlanProduction
{
    public partial class FormWaiting : Form
    {
        private int Cnt = 0;

        public FormWaiting()
        {
            InitializeComponent();
        }

        private void timer1_Tick(object sender, EventArgs e)
        {
            Cnt += 1;
            label1.Text = label1.Text.Replace(".", "") + new string('.', Cnt);
            if (Cnt >= 5)
            {
                label1.Text = label1.Text.Replace(".", "");
                Cnt = 0;
            }
        }

        private void FormWaiting_FormClosing(object sender, FormClosingEventArgs e)
        {
            timer1.Stop();
            timer1.Dispose();
        }

        private void FormWaiting_Load(object sender, EventArgs e)
        {
            timer1.Start();
        }
    }

}
