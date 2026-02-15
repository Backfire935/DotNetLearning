using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WinFormsApp1.CovariantAndInversion
{
    public interface IMyOut<out T>
    {
            T ToPerson();
    }
}
