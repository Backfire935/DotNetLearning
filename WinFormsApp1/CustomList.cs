using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WinFormsApp1
{
    public class CustomList<T>
    {
        public T[] CustomStack { get; }

        public int Size { get; }
        private int _currentCount;

        public CustomList(int size)
        {
            this.Size = size;
            CustomStack = new T[size];
        }

        public void push(T data)
        {
            if (data is null) throw new Exception("不能push一个空值");
            if(_currentCount < Size)
            {
                CustomStack[_currentCount] = data;
                _currentCount++;
            }
            else
            {
                throw new Exception("超出初始化长度");
            }
        }

        public T pop()
        {
            if(_currentCount > 0)
            {
                T temp = CustomStack[_currentCount-1];
                CustomStack[_currentCount-1] = default;
                _currentCount--;
                return temp;
            }
            else
            {
                throw new Exception("CustomList已空");
            }
        }
    }
}
