// Mirrors KalikPhysics.cs, including step order. Positions in millimetres.
export const bean = (X,Y,State=0) => ({ X,Y,State,U:0,V:0,Hits:0,Upright:false });
const Distance = (x,y) => Math.sqrt(x*x + y*y);

export function run(beans, shooter, x, y, extra, error, record, yard = 2600) {
    if (yard == 4200 && y > 3700) yard = 8200;
    const dt = 0.005, drag = 1800;
    let a = beans[shooter];
    let dx = x-a.X, dy = y-a.Y;
    let length = Distance(dx, dy);
    if (length == 0) return;
    // Turn the aim sideways, then normalise to preserve the selected range.
    let skew = (yard == 2600 ? error : error * 0.42) * (0.023 + 9 / length);
    let u = dx - dy*skew, v = dy + dx*skew;
    let scale = Math.sqrt(2*drag*(length+extra)) / Distance(u,v);
    a.U = u*scale;
    a.V = v*scale;
    for (let step = 0; step < 1200; step++)
    {
        let moving = false;
        for (const b of beans)
        {
            if (b.State != 0) continue;
            let speed = Distance(b.U,b.V);
            if (speed == 0) continue;
            moving = true;
            let t = speed < drag*dt ? speed/drag : dt;
            let travel = t*(1 - drag*t/(2*speed));
            b.X += b.U*travel;
            b.Y += b.V*travel;
            let ratio = speed <= drag*dt ? 0 : 1 - drag*dt/speed;
            b.U *= ratio;
            b.V *= ratio;
            if (b.X < 0 || b.X > 2000 || b.Y < 0 || b.Y > yard) b.State = 2;
            else if (yard == 2600 && Distance(b.X-1000,b.Y-2300) <= 65 && speed*ratio <= 560) b.State = 1;
        }
        if (!moving) break;
        for (let i = 0; i < beans.length; i++)
        for (let j = i+1; j < beans.length; j++)
        {
            let p = beans[i];
            let q = beans[j];
            if (p.State != 0 || q.State != 0) continue;
            let rx = q.X-p.X, ry = q.Y-p.Y;
            let d = Distance(rx,ry);
            if (d >= 96 || d == 0) continue;
            let nx = rx/d, ny = ry/d;
            let offset = (96-d)/2;
            p.X -= offset*nx;
            p.Y -= offset*ny;
            q.X += offset*nx;
            q.Y += offset*ny;
            let impulse = 0.87*((p.U-q.U)*nx + (p.V-q.V)*ny);
            if (impulse <= 0) continue;
            if (impulse >= 450) p.Upright = q.Upright = false;
            p.U -= impulse*nx;
            p.V -= impulse*ny;
            q.U += impulse*nx;
            q.V += impulse*ny;
            p.Hits |= 1 << j;
            q.Hits |= 1 << i;
        }
        for (const b of beans)
            if (b.State == 0 && (b.X < 0 || b.X > 2000 || b.Y < 0 || b.Y > yard)) b.State = 2;
        record?.();
    }
}
