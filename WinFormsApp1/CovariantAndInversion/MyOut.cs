using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WinFormsApp1.CovariantAndInversion
{
    public class MyOut<T> : IMyOut<T>
    {
        public T ListMyOut;

        public MyOut()
        {
            ListMyOut = default;
        }

        public MyOut(T temp)
        {
            ListMyOut = temp;
        }

        public T ToPerson()
        {
            return ListMyOut;
        }
    }
}
